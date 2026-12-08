using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;

namespace Backend.Tests;

public class OrderRestoreTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    private async Task<OrderDto> Create(int quantity = 1, string? company = null)
    {
        var month = MonthBoundary.CurrentMonth();
        return await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: month, quantity: quantity, company: company ?? "KLIENT-A"));
    }

    private async Task<List<RemovedOrderDto>> Removed() =>
        (await client.GetFromJsonAsync<List<RemovedOrderDto>>("/api/orders/removed", OrdersTestSupport.Json))!;

    [Fact]
    public async Task RemovedList_ContainsOnlyRemovedOrdersNewestFirst()
    {
        var active = await Create();
        var first = await Create(company: "PIERWSZE");
        var second = await Create(company: "DRUGIE");
        await client.DeleteAsync($"/api/orders/{first.Id}");
        await Task.Delay(20);
        await client.DeleteAsync($"/api/orders/{second.Id}");

        var removed = await Removed();

        Assert.DoesNotContain(removed, x => x.Id == active.Id);
        var ids = removed.Select(x => x.Id).ToList();
        Assert.True(ids.IndexOf(second.Id) < ids.IndexOf(first.Id));
        var entry = removed.Single(x => x.Id == first.Id);
        Assert.Equal("PIERWSZE", entry.Company);
        Assert.Equal(first.OrderNumber, entry.OrderNumber);
        Assert.Equal("WP", entry.FanTypeCode);
        Assert.Equal(first.ProductionMonth, entry.ProductionMonth);
        Assert.Equal(DateTimeKind.Utc, entry.RemovedAt.Kind);
    }

    [Fact]
    public async Task Restore_BringsTheOrderBackWithItsNumberStatusesAndUnits()
    {
        var order = await Create(quantity: 3);
        var stageId = order.Stages.Single(x => x.Code == "W").StageId;
        await client.SetUnitStageStatus(order.Id, 2, stageId, "InProgress");
        await client.SetStageStatus(order.Id, stageId, "Todo");
        await client.SetUnitStageStatus(order.Id, 2, stageId, "InProgress");
        await client.DeleteAsync($"/api/orders/{order.Id}");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/orders/{order.Id}")).StatusCode);

        var response = await client.PostAsync($"/api/orders/{order.Id}/restore", null);
        var restored = await DictionaryEditSupport.Read<OrderDto>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(order.OrderNumber, restored.OrderNumber);
        Assert.Equal(3, restored.Units.Count);
        Assert.Equal(ProductionTaskStatus.InProgress, restored.Units[1].Stages.Single(x => x.StageId == stageId).Status);
        Assert.Contains(await client.GetOrders($"?month={order.ProductionMonth}"), x => x.Id == order.Id);
        Assert.DoesNotContain(await Removed(), x => x.Id == order.Id);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/orders/{order.Id}")).StatusCode);
    }

    [Fact]
    public async Task Restore_ReturnsNotFoundForActiveAndUnknownOrders()
    {
        var active = await Create();

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/orders/{active.Id}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/orders/999999/restore", null)).StatusCode);
    }

    [Fact]
    public async Task Restore_CanBeRepeatedAfterAnotherDeletion()
    {
        var order = await Create();
        await client.DeleteAsync($"/api/orders/{order.Id}");
        await client.PostAsync($"/api/orders/{order.Id}/restore", null);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/orders/{order.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/orders/{order.Id}/restore", null)).StatusCode);
    }

    [Fact]
    public async Task Restore_KeepsOrderWithRemovedFanTypeVisibleAndMarked()
    {
        var typeResponse = await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code = "RESTM", name = "Typ", displayOrder = 9 });
        var typeId = (await DictionaryEditSupport.Read<Backend.Dictionaries.FanTypeDto>(typeResponse)).Id;
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(typeId, month: "2043-01"));
        await client.DeleteAsync($"/api/orders/{order.Id}");
        await client.DeleteAsync($"/api/dictionaries/fan-types/{typeId}");

        var restored = await DictionaryEditSupport.Read<OrderDto>(await client.PostAsync($"/api/orders/{order.Id}/restore", null));

        Assert.True(restored.FanTypeRemoved);
        Assert.Equal("RESTM", restored.FanTypeCode);
    }

    [Fact]
    public async Task NewOrderTakesTheFreedNumber_AndRestoreGetsAnotherOne()
    {
        var order = await Create();
        await client.DeleteAsync($"/api/orders/{order.Id}");
        var next = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: order.ProductionMonth));
        var restored = await DictionaryEditSupport.Read<OrderDto>(await client.PostAsync($"/api/orders/{order.Id}/restore", null));

        var all = await client.GetOrders($"?month={order.ProductionMonth}");

        Assert.Equal(all.Count, all.Select(x => x.OrderNumber).Distinct().Count());
        Assert.Equal(order.OrderNumber, next.OrderNumber);
        Assert.NotEqual(next.OrderNumber, restored.OrderNumber);
    }
}
