using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class OrderUpdateTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task UpdateOrder_ChangesFieldsAndKeepsOrderNumber()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2029-01"));

        var response = await client.PutAsJsonAsync(
            $"/api/orders/{created.Id}",
            OrdersTestSupport.OrderBody(fanTypeId, month: "2029-01", model: "Nowy model", company: "EMSIL", quantity: 4, isUrgent: true, motorNote: "P", notes: "Uwagi"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = await client.GetOrder(created.Id);
        Assert.Equal(created.OrderNumber, fetched.OrderNumber);
        Assert.Equal("Nowy model", fetched.ModelOrService);
        Assert.Equal("EMSIL", fetched.Company);
        Assert.Equal(4, fetched.Quantity);
        Assert.True(fetched.IsUrgent);
        Assert.Equal("P", fetched.MotorNote);
        Assert.Equal("Uwagi", fetched.Notes);
    }

    [Fact]
    public async Task UpdateOrder_ChangesMaterialAndKeepsItWhenNotProvided()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        var stainless = await client.GetMaterialId("316");
        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2029-10"));

        await client.PutAsJsonAsync($"/api/orders/{created.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2029-10", materialId: stainless));
        Assert.Equal("316", (await client.GetOrder(created.Id)).MaterialCode);

        await client.PutAsJsonAsync($"/api/orders/{created.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2029-10", company: "PIECO"));
        var kept = await client.GetOrder(created.Id);

        Assert.Equal("316", kept.MaterialCode);
        Assert.Equal("PIECO", kept.Company);
    }

    [Fact]
    public async Task UpdateOrder_RejectsUnknownMaterial()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2029-11"));

        var response = await client.PutAsJsonAsync($"/api/orders/{created.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2029-11", materialId: 9999));

        await OrdersTestSupport.AssertValidationError(response, "materialId");
    }

    [Fact]
    public async Task UpdateOrder_ReturnsNotFoundForUnknownIdAndValidationErrorForInvalidBody()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2029-02"));

        var missing = await client.PutAsJsonAsync("/api/orders/999999", OrdersTestSupport.OrderBody(fanTypeId));
        var invalid = await client.PutAsJsonAsync($"/api/orders/{created.Id}", OrdersTestSupport.OrderBody(fanTypeId, quantity: 0));

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await OrdersTestSupport.AssertValidationError(invalid, "quantity");
    }

    [Fact]
    public async Task UpdateOrder_ChangingFanType_PreservesStartedPartsAndRealignsTheRest()
    {
        var wpId = await client.GetFanTypeId("WP");
        var wpmId = await client.GetFanTypeId("WPM");
        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(wpId, month: "2029-03"));
        await client.SetPartStatus(created.Id, PartId(created, "S"), "InProgress");
        await client.SetPartStatus(created.Id, PartId(created, "TN"), "Done");

        var response = await client.PutAsJsonAsync($"/api/orders/{created.Id}", OrdersTestSupport.OrderBody(wpmId, month: "2029-03"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await client.GetOrder(created.Id);
        Assert.Equal("WPM", updated.FanTypeCode);
        Assert.Equal(ProductionTaskStatus.InProgress, StatusOf(updated, "S"));
        Assert.Equal(ProductionTaskStatus.Done, StatusOf(updated, "TN"));
        Assert.Equal(ProductionTaskStatus.Todo, StatusOf(updated, "TW2"));
        Assert.Equal(ProductionTaskStatus.Todo, StatusOf(updated, "PW"));
        Assert.Equal(ProductionTaskStatus.Todo, StatusOf(updated, "Ł"));
        Assert.Equal(ProductionTaskStatus.NotApplicable, StatusOf(updated, "BN"));
        Assert.Equal(ProductionTaskStatus.NotApplicable, StatusOf(updated, "KW"));
    }

    [Fact]
    public async Task UpdateOrder_ChangingToService_MarksUntouchedPartsAsNotApplicable()
    {
        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2029-04"));

        await client.PutAsJsonAsync($"/api/orders/{created.Id}", OrdersTestSupport.OrderBody(await client.GetFanTypeId("USLUGA"), month: "2029-04"));

        var updated = await client.GetOrder(created.Id);
        Assert.All(updated.CuttingParts, part => Assert.Equal(ProductionTaskStatus.NotApplicable, part.Status));
    }

    [Fact]
    public async Task PatchStage_UpdatesStatusAndReturnsStage()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2029-05"));
        var stageId = order.Stages.Single(x => x.Code == "Sp").StageId;

        var response = await client.SetStageStatus(order.Id, stageId, "InProgress");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stage = await response.Content.ReadFromJsonAsync<OrderStageDto>(OrdersTestSupport.Json);
        Assert.Equal(ProductionTaskStatus.InProgress, stage!.Status);
        Assert.Equal(ProductionTaskStatus.InProgress, (await client.GetOrder(order.Id)).Stages.Single(x => x.Code == "Sp").Status);
    }

    [Fact]
    public async Task PatchCuttingPart_UpdatesStatusIncludingNotApplicable()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2029-06"));

        var done = await client.SetPartStatus(order.Id, PartId(order, "Ł"), "Done");
        var notApplicable = await client.SetPartStatus(order.Id, PartId(order, "TW"), "NotApplicable");

        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Equal(HttpStatusCode.OK, notApplicable.StatusCode);
        var updated = await client.GetOrder(order.Id);
        Assert.Equal(ProductionTaskStatus.Done, StatusOf(updated, "Ł"));
        Assert.Equal(ProductionTaskStatus.NotApplicable, StatusOf(updated, "TW"));
    }

    [Fact]
    public async Task Patch_RejectsInvalidStatusValues()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2029-07"));
        var stageId = order.Stages[0].StageId;
        var partId = PartId(order, "Ł");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.SetStageStatus(order.Id, stageId, "Bogus")).StatusCode);
        await OrdersTestSupport.AssertValidationError(await client.SetStageStatus(order.Id, stageId, 7), "status");
        await OrdersTestSupport.AssertValidationError(await client.PatchAsJsonAsync($"/api/orders/{order.Id}/stages/{stageId}", new { }), "status");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SetPartStatus(order.Id, partId, "Bogus")).StatusCode);
        await OrdersTestSupport.AssertValidationError(await client.SetPartStatus(order.Id, partId, 7), "status");
        Assert.Equal(ProductionTaskStatus.Todo, (await client.GetOrder(order.Id)).Stages[0].Status);
    }

    [Fact]
    public async Task Patch_ReturnsNotFoundForUnknownOrderStageOrPart()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2029-08"));

        Assert.Equal(HttpStatusCode.NotFound, (await client.SetStageStatus(999999, order.Stages[0].StageId, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetStageStatus(order.Id, 999999, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetPartStatus(999999, PartId(order, "Ł"), "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetPartStatus(order.Id, 999999, "Done")).StatusCode);
    }

    [Fact]
    public async Task DeleteOrder_SoftDeletesAndHidesTheOrderEverywhereButKeepsItsRows()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2029-09"));

        var deleted = await client.DeleteAsync($"/api/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/orders/{order.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/orders/{order.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2029-09"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetStageStatus(order.Id, order.Stages[0].StageId, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetPartStatus(order.Id, PartId(order, "Ł"), "Done")).StatusCode);
        Assert.DoesNotContain(await client.GetOrders("?month=2029-09&includeArchived=true"), x => x.Id == order.Id);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.NotNull((await db.Orders.SingleAsync(x => x.Id == order.Id)).RemovedAt);
        Assert.True(await db.OrderStages.AnyAsync(x => x.OrderId == order.Id));
        Assert.True(await db.OrderCuttingParts.AnyAsync(x => x.OrderId == order.Id));
    }

    [Fact]
    public async Task DeleteOrder_DoesNotReuseTheOrderNumberOfARemovedOrder()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        var first = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2029-10"));
        await client.DeleteAsync($"/api/orders/{first.Id}");

        var second = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2029-10"));

        Assert.True(second.OrderNumber > first.OrderNumber);
    }

    private static int PartId(OrderDto order, string code) => order.CuttingParts.Single(x => x.Code == code).CuttingPartId;

    private static ProductionTaskStatus StatusOf(OrderDto order, string code) => order.CuttingParts.Single(x => x.Code == code).Status;
}
