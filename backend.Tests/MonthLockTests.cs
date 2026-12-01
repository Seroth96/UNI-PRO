using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Attendance;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class MonthLockTests(LockedMonthsApiFactory factory) : IClassFixture<LockedMonthsApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    private void Today(int year, int month, int day) => factory.Clock.Set(year, month, day);

    private async Task<OrderDto> Create(string month)
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        return await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: month));
    }

    private async Task MarkGotDone(OrderDto order)
    {
        var got = order.Stages.Single(x => x.Code == "GOT");
        Assert.Equal(HttpStatusCode.OK, (await client.SetStageStatus(order.Id, got.StageId, "Done")).StatusCode);
    }

    private Task<HttpResponseMessage> Ship(int id, string status, string? month = null) =>
        client.PatchAsJsonAsync($"/api/orders/{id}/shipping", new { status, month });

    private async Task<OrderDto> CreatePaid(string month, int year, int monthNumber, int day)
    {
        Today(year, monthNumber, day);
        var order = await Create(month);
        await MarkGotDone(order);
        Assert.Equal(HttpStatusCode.OK, (await Ship(order.Id, "ReadyToShip")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Ship(order.Id, "Paid")).StatusCode);
        return order;
    }

    private static async Task AssertLocked(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(MonthLock.Message, body.GetProperty("detail").GetString());
    }

    private async Task<List<int>> Ids(string month) =>
        (await client.GetOrders($"?month={month}&includeCarryOver=true")).Select(x => x.Id).ToList();

    [Fact]
    public async Task Shipping_WithAnEarlierMonthStampsTheOrderInThatMonthAndHidesItFromTheCurrentOne()
    {
        Today(2026, 12, 15);
        var order = await Create("2026-11");
        await MarkGotDone(order);

        Assert.Equal(HttpStatusCode.OK, (await Ship(order.Id, "ReadyToShip", "2026-11")).StatusCode);
        var paid = await (await Ship(order.Id, "Paid", "2026-11")).Content.ReadFromJsonAsync<OrderDto>(OrdersTestSupport.Json);

        Assert.Equal("2026-11", MonthBoundary.MonthOf(paid!.PaidAt!.Value));
        Assert.Equal("2026-11", MonthBoundary.MonthOf(paid.ReadyToShipAt!.Value));
        Assert.Contains(order.Id, await Ids("2026-11"));
        Assert.DoesNotContain(order.Id, await Ids("2026-12"));
    }

    [Fact]
    public async Task Shipping_WithTheCurrentMonthOrNoMonthUsesTheClock()
    {
        Today(2026, 12, 15);
        var first = await Create("2026-12");
        var second = await Create("2026-12");
        await MarkGotDone(first);
        await MarkGotDone(second);
        await Ship(first.Id, "ReadyToShip", "2026-12");
        await Ship(second.Id, "ReadyToShip");

        var paidFirst = await (await Ship(first.Id, "Paid", "2026-12")).Content.ReadFromJsonAsync<OrderDto>(OrdersTestSupport.Json);
        var paidSecond = await (await Ship(second.Id, "Paid")).Content.ReadFromJsonAsync<OrderDto>(OrdersTestSupport.Json);

        Assert.Equal(new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc), paidFirst!.PaidAt!.Value.ToUniversalTime());
        Assert.Equal(paidFirst.PaidAt, paidSecond!.PaidAt);
    }

    [Fact]
    public async Task Shipping_ValidatesTheMonthField()
    {
        Today(2026, 12, 15);
        var order = await Create("2026-12");

        await OrdersTestSupport.AssertValidationError(await Ship(order.Id, "ReadyToShip", "grudzień"), "month");
        await OrdersTestSupport.AssertValidationError(await Ship(order.Id, "ReadyToShip", "2027-01"), "month");
    }

    [Fact]
    public async Task Create_IsAllowedForTheCurrentMonthAndTwoMonthsBackButNotEarlier()
    {
        Today(2026, 12, 15);
        var fanTypeId = await client.GetFanTypeId("WP");

        foreach (var month in new[] { "2026-12", "2026-11", "2026-10" })
        {
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(fanTypeId, month: month))).StatusCode);
        }

        await AssertLocked(await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(fanTypeId, month: "2026-09")));
    }

    [Fact]
    public async Task Update_IsBlockedWhenTheRequestedMonthIsTooOld()
    {
        Today(2026, 12, 15);
        var order = await Create("2026-12");
        var fanTypeId = await client.GetFanTypeId("WP");

        await AssertLocked(await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2026-09")));
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2026-10"))).StatusCode);
    }

    [Fact]
    public async Task OrdersClosedMoreThanTwoMonthsAgoAreReadOnly()
    {
        var order = await CreatePaid("2026-08", 2026, 8, 20);
        Today(2026, 12, 15);
        var fanTypeId = await client.GetFanTypeId("WP");
        var got = order.Stages.Single(x => x.Code == "GOT");
        var part = order.CuttingParts.First();

        await AssertLocked(await client.SetStageStatus(order.Id, got.StageId, "Todo"));
        await AssertLocked(await client.SetPartStatus(order.Id, part.CuttingPartId, "Done"));
        await AssertLocked(await client.SetUnitStageStatus(order.Id, 1, got.StageId, "Done"));
        await AssertLocked(await client.SetUnitPartStatus(order.Id, 1, part.CuttingPartId, "Done"));
        await AssertLocked(await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2026-12")));
        await AssertLocked(await client.DeleteAsync($"/api/orders/{order.Id}"));
        await AssertLocked(await Ship(order.Id, "ReadyToShip"));
        await AssertLocked(await Ship(order.Id, "Paid", "2026-08"));
        Assert.NotNull((await client.GetOrder(order.Id)).PaidAt);
    }

    [Fact]
    public async Task ShippingInAnOldTableIsBlockedEvenForACurrentOrder()
    {
        Today(2026, 12, 15);
        var order = await Create("2026-12");
        await MarkGotDone(order);

        await AssertLocked(await Ship(order.Id, "ReadyToShip", "2026-09"));
        Assert.Equal(HttpStatusCode.OK, (await Ship(order.Id, "ReadyToShip", "2026-10")).StatusCode);
    }

    [Fact]
    public async Task UnfinishedOldOrdersCarriedOverToTheCurrentMonthStayEditable()
    {
        Today(2026, 8, 20);
        var order = await Create("2026-08");
        Today(2026, 12, 15);
        var stage = order.Stages.First(x => x.Code != "GOT");

        Assert.Contains(order.Id, await Ids("2026-12"));
        Assert.Equal(HttpStatusCode.OK, (await client.SetStageStatus(order.Id, stage.StageId, "InProgress")).StatusCode);
    }

    [Fact]
    public async Task Restore_IsBlockedForOrdersFromTooOldMonths()
    {
        Today(2026, 8, 20);
        var order = await Create("2026-08");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Orders.Where(x => x.Id == order.Id).ExecuteUpdateAsync(x => x.SetProperty(o => o.RemovedAt, DateTime.UtcNow));
        }

        Today(2026, 12, 15);

        await AssertLocked(await client.PostAsync($"/api/orders/{order.Id}/restore", null));
    }

    [Fact]
    public async Task Attendance_IsEditableForTheCurrentMonthAndTwoMonthsBackButNotEarlier()
    {
        Today(2026, 12, 15);
        var created = await client.PostAsJsonAsync("/api/employees", new { firstName = "Blok", lastName = "Miesięcy", displayOrder = 0 });
        var employeeId = (await created.Content.ReadFromJsonAsync<EmployeeDto>(OrdersTestSupport.Json))!.Id;
        var body = new { status = "Vacation" };

        foreach (var date in new[] { "2026-12-05", "2026-11-30", "2026-10-01" })
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/attendance/{employeeId}/{date}", body)).StatusCode);
        }

        await AssertLocked(await client.PutAsJsonAsync($"/api/attendance/{employeeId}/2026-09-30", body));
        await AssertLocked(await client.DeleteAsync($"/api/attendance/{employeeId}/2026-09-30"));
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/attendance/{employeeId}/2026-10-01")).StatusCode);
    }
}
