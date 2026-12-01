using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class OrderUnitTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClientAt(2050, 1, 15);
    private static int month;

    private static string NextMonth() => $"2040-{Interlocked.Increment(ref month) % 12 + 1:00}";

    private async Task<OrderDto> Create(int quantity, string fanType = "WP") =>
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId(fanType), month: NextMonth(), quantity: quantity));

    private static OrderStageDto Stage(OrderDto order, string code) => order.Stages.Single(x => x.Code == code);

    private static OrderCuttingPartDto Part(OrderDto order, string code) => order.CuttingParts.Single(x => x.Code == code);

    private static ProductionTaskStatus UnitStage(OrderDto order, int unit, string code) =>
        order.Units.Single(x => x.UnitNumber == unit).Stages.Single(x => x.StageId == Stage(order, code).StageId).Status;

    private static ProductionTaskStatus UnitPart(OrderDto order, int unit, string code) =>
        order.Units.Single(x => x.UnitNumber == unit).CuttingParts.Single(x => x.CuttingPartId == Part(order, code).CuttingPartId).Status;

    private async Task SetUnitStage(OrderDto order, int unit, string code, string status)
    {
        var response = await client.SetUnitStageStatus(order.Id, unit, Stage(order, code).StageId, status);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpResponseMessage> Resize(OrderDto order, int quantity) =>
        await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(order.FanTypeId, month: order.ProductionMonth, quantity: quantity));

    [Fact]
    public async Task Create_WithQuantityOne_HasNoUnitsAndNoDoneCounts()
    {
        var order = await Create(1);

        Assert.Empty(order.Units);
        Assert.All(order.Stages, stage => Assert.Null(stage.DoneCount));
        Assert.All(order.CuttingParts, part => Assert.Null(part.DoneCount));
    }

    [Fact]
    public async Task Create_WithQuantityThree_CreatesThreeUnitsWithTheSameStartingStatusesAsTheMainRow()
    {
        var order = await Create(3);

        Assert.Equal([1, 2, 3], order.Units.Select(x => x.UnitNumber));
        foreach (var unit in order.Units)
        {
            Assert.Equal(order.Stages.Select(x => x.StageId), unit.Stages.Select(x => x.StageId));
            Assert.All(unit.Stages, stage => Assert.Equal(ProductionTaskStatus.Todo, stage.Status));
            Assert.Equal(order.CuttingParts.Select(x => x.CuttingPartId), unit.CuttingParts.Select(x => x.CuttingPartId));
            foreach (var part in unit.CuttingParts)
            {
                Assert.Equal(order.CuttingParts.Single(x => x.CuttingPartId == part.CuttingPartId).Status, part.Status);
            }
        }

        Assert.Equal(ProductionTaskStatus.Todo, UnitPart(order, 2, "Ł"));
        Assert.Equal(ProductionTaskStatus.NotApplicable, UnitPart(order, 2, "TW2"));
        Assert.All(order.Stages, stage => Assert.Equal(0, stage.DoneCount));
    }

    [Fact]
    public async Task ListEndpoint_ReturnsUnitsOnlyForMultiUnitOrders()
    {
        var single = await Create(1);
        var multi = await Create(2);

        var orders = await client.GetOrders($"?month={single.ProductionMonth}");
        var multiOrders = await client.GetOrders($"?month={multi.ProductionMonth}");

        Assert.Empty(orders.Single(x => x.Id == single.Id).Units);
        Assert.Equal(2, multiOrders.Single(x => x.Id == multi.Id).Units.Count);
    }

    [Fact]
    public async Task Create_RejectsQuantityAboveTheLimit()
    {
        var response = await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: NextMonth(), quantity: OrderUnits.MaxQuantity + 1));

        await OrdersTestSupport.AssertValidationError(response, "quantity");
    }

    [Fact]
    public async Task UnitUpdate_RecomputesTheMainRowThroughTodoInProgressAndDone()
    {
        var order = await Create(3);

        await SetUnitStage(order, 1, "Sp", "Done");
        var afterFirst = await client.GetOrder(order.Id);
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(afterFirst, "Sp").Status);
        Assert.Equal(1, Stage(afterFirst, "Sp").DoneCount);

        await SetUnitStage(order, 2, "Sp", "Done");
        await SetUnitStage(order, 3, "Sp", "InProgress");
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(await client.GetOrder(order.Id), "Sp").Status);

        await SetUnitStage(order, 3, "Sp", "Done");
        var done = await client.GetOrder(order.Id);
        Assert.Equal(ProductionTaskStatus.Done, Stage(done, "Sp").Status);
        Assert.Equal(3, Stage(done, "Sp").DoneCount);

        foreach (var unit in new[] { 1, 2, 3 })
        {
            await SetUnitStage(order, unit, "Sp", "Todo");
        }

        Assert.Equal(ProductionTaskStatus.Todo, Stage(await client.GetOrder(order.Id), "Sp").Status);
    }

    [Fact]
    public async Task UnitUpdate_SetsMainToNotApplicableOnlyWhenAllUnitsAre()
    {
        var order = await Create(2);

        await SetUnitStage(order, 1, "Wy", "NotApplicable");
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(await client.GetOrder(order.Id), "Wy").Status);

        await SetUnitStage(order, 2, "Wy", "NotApplicable");
        Assert.Equal(ProductionTaskStatus.NotApplicable, Stage(await client.GetOrder(order.Id), "Wy").Status);
    }

    [Fact]
    public async Task UnitUpdate_OfTheFinalStageSetsAndClearsCompletedAtOnTheMainRow()
    {
        var order = await Create(2);

        await SetUnitStage(order, 1, "GOT", "Done");
        var partly = await client.GetOrder(order.Id);
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(partly, "GOT").Status);
        Assert.Null(Stage(partly, "GOT").CompletedAt);

        await SetUnitStage(order, 2, "GOT", "Done");
        var finished = await client.GetOrder(order.Id);
        Assert.Equal(ProductionTaskStatus.Done, Stage(finished, "GOT").Status);
        Assert.NotNull(Stage(finished, "GOT").CompletedAt);

        await SetUnitStage(order, 2, "GOT", "InProgress");
        var reopened = await client.GetOrder(order.Id);
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(reopened, "GOT").Status);
        Assert.Null(Stage(reopened, "GOT").CompletedAt);
    }

    [Fact]
    public async Task UnitUpdate_ResponseCarriesTheUnitStatusAndTheRecomputedMainRow()
    {
        var order = await Create(2);

        var response = await client.SetUnitStageStatus(order.Id, 1, Stage(order, "Sp").StageId, "Done");
        var body = await DictionaryEditSupport.Read<UnitStageStatusDto>(response);

        Assert.Equal(1, body.UnitNumber);
        Assert.Equal(ProductionTaskStatus.Done, body.Status);
        Assert.Equal(ProductionTaskStatus.InProgress, body.Main.Status);
        Assert.Equal(1, body.Main.DoneCount);
    }

    [Fact]
    public async Task UnitUpdate_OfCuttingPartRecomputesTheMainPartAndDoneCount()
    {
        var order = await Create(4);
        var partId = Part(order, "Ł").CuttingPartId;

        foreach (var unit in new[] { 1, 2 })
        {
            var response = await client.SetUnitPartStatus(order.Id, unit, partId, "Done");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var partly = await client.GetOrder(order.Id);
        Assert.Equal(ProductionTaskStatus.InProgress, Part(partly, "Ł").Status);
        Assert.Equal(2, Part(partly, "Ł").DoneCount);

        foreach (var unit in new[] { 3, 4 })
        {
            await client.SetUnitPartStatus(order.Id, unit, partId, "Done");
        }

        var done = await client.GetOrder(order.Id);
        Assert.Equal(ProductionTaskStatus.Done, Part(done, "Ł").Status);
        Assert.Equal(4, Part(done, "Ł").DoneCount);
        Assert.Equal(ProductionTaskStatus.NotApplicable, Part(done, "TW2").Status);
    }

    [Fact]
    public async Task UnitUpdate_ReturnsNotFoundForUnknownUnitsStagesPartsAndOrders_AndRejectsInvalidStatus()
    {
        var multi = await Create(2);
        var single = await Create(1);
        var stageId = Stage(multi, "Sp").StageId;
        var partId = Part(multi, "Ł").CuttingPartId;

        Assert.Equal(HttpStatusCode.NotFound, (await client.SetUnitStageStatus(multi.Id, 0, stageId, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetUnitStageStatus(multi.Id, 3, stageId, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetUnitStageStatus(multi.Id, 1, 999999, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetUnitStageStatus(999999, 1, stageId, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetUnitStageStatus(single.Id, 1, stageId, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetUnitPartStatus(multi.Id, 3, partId, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SetUnitPartStatus(multi.Id, 1, 999999, "Done")).StatusCode);
        await OrdersTestSupport.AssertValidationError(await client.SetUnitStageStatus(multi.Id, 1, stageId, 7), "status");
        await OrdersTestSupport.AssertValidationError(await client.SetUnitPartStatus(multi.Id, 1, partId, null), "status");
    }

    [Fact]
    public async Task UnitUpdate_IsNotAllowedForRemovedOrders()
    {
        var order = await Create(2);
        await client.DeleteAsync($"/api/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.NotFound, (await client.SetUnitStageStatus(order.Id, 1, Stage(order, "Sp").StageId, "Done")).StatusCode);
    }

    [Fact]
    public async Task MainUpdate_OverwritesEveryUnit()
    {
        var order = await Create(3);
        await SetUnitStage(order, 1, "Sp", "Done");
        await SetUnitStage(order, 2, "Sp", "InProgress");

        var response = await client.SetStageStatus(order.Id, Stage(order, "Sp").StageId, "Done");
        var body = await DictionaryEditSupport.Read<OrderStageDto>(response);
        var done = await client.GetOrder(order.Id);

        Assert.Equal(3, body.DoneCount);
        Assert.Equal(ProductionTaskStatus.Done, Stage(done, "Sp").Status);
        Assert.All([1, 2, 3], unit => Assert.Equal(ProductionTaskStatus.Done, UnitStage(done, unit, "Sp")));

        await client.SetStageStatus(order.Id, Stage(order, "Sp").StageId, "Todo");
        var reset = await client.GetOrder(order.Id);
        Assert.Equal(0, Stage(reset, "Sp").DoneCount);
        Assert.All([1, 2, 3], unit => Assert.Equal(ProductionTaskStatus.Todo, UnitStage(reset, unit, "Sp")));
    }

    [Fact]
    public async Task MainUpdate_OfCuttingPartOverwritesEveryUnitAndKeepsCompletedAtLogicForTheFinalStage()
    {
        var order = await Create(3);
        var partId = Part(order, "Ł").CuttingPartId;
        await client.SetUnitPartStatus(order.Id, 1, partId, "Done");

        await client.SetPartStatus(order.Id, partId, "InProgress");
        await client.SetStageStatus(order.Id, Stage(order, "GOT").StageId, "Done");

        var updated = await client.GetOrder(order.Id);
        Assert.All([1, 2, 3], unit => Assert.Equal(ProductionTaskStatus.InProgress, UnitPart(updated, unit, "Ł")));
        Assert.NotNull(Stage(updated, "GOT").CompletedAt);
        Assert.All([1, 2, 3], unit => Assert.Equal(ProductionTaskStatus.Done, UnitStage(updated, unit, "GOT")));
    }

    [Fact]
    public async Task MainUpdate_OnSingleUnitOrderStillWorksWithoutUnits()
    {
        var order = await Create(1);

        var response = await client.SetStageStatus(order.Id, Stage(order, "Sp").StageId, "Done");
        var body = await DictionaryEditSupport.Read<OrderStageDto>(response);

        Assert.Equal(ProductionTaskStatus.Done, body.Status);
        Assert.Null(body.DoneCount);
        Assert.Empty((await client.GetOrder(order.Id)).Units);
    }

    [Fact]
    public async Task Quantity_FromOneToThree_CopiesTheMainStatusesToEveryNewUnit()
    {
        var order = await Create(1);
        await client.SetStageStatus(order.Id, Stage(order, "Sp").StageId, "InProgress");
        await client.SetStageStatus(order.Id, Stage(order, "W").StageId, "Done");
        await client.SetPartStatus(order.Id, Part(order, "Ł").CuttingPartId, "Done");

        var response = await Resize(order, 3);
        var resized = await DictionaryEditSupport.Read<OrderDto>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, resized.Units.Count);
        Assert.All([1, 2, 3], unit =>
        {
            Assert.Equal(ProductionTaskStatus.InProgress, UnitStage(resized, unit, "Sp"));
            Assert.Equal(ProductionTaskStatus.Done, UnitStage(resized, unit, "W"));
            Assert.Equal(ProductionTaskStatus.Done, UnitPart(resized, unit, "Ł"));
        });
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(resized, "Sp").Status);
        Assert.Equal(ProductionTaskStatus.Done, Stage(resized, "W").Status);
        Assert.Equal(3, Stage(resized, "W").DoneCount);
    }

    [Fact]
    public async Task Quantity_FromThreeToFive_AddsUnitsWithStartingStatusesAndReopensFinishedRows()
    {
        var order = await Create(3);
        await client.SetStageStatus(order.Id, Stage(order, "GOT").StageId, "Done");
        await client.SetPartStatus(order.Id, Part(order, "Ł").CuttingPartId, "Done");

        var resized = await DictionaryEditSupport.Read<OrderDto>(await Resize(order, 5));

        Assert.Equal(5, resized.Units.Count);
        Assert.Equal(ProductionTaskStatus.Done, UnitStage(resized, 3, "GOT"));
        Assert.Equal(ProductionTaskStatus.Todo, UnitStage(resized, 4, "GOT"));
        Assert.Equal(ProductionTaskStatus.Todo, UnitStage(resized, 5, "GOT"));
        Assert.Equal(ProductionTaskStatus.Todo, UnitPart(resized, 4, "Ł"));
        Assert.Equal(ProductionTaskStatus.NotApplicable, UnitPart(resized, 5, "TW2"));
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(resized, "GOT").Status);
        Assert.Null(Stage(resized, "GOT").CompletedAt);
        Assert.Equal(ProductionTaskStatus.InProgress, Part(resized, "Ł").Status);
        Assert.Equal(3, Stage(resized, "GOT").DoneCount);
    }

    [Fact]
    public async Task Quantity_FromFiveToTwo_DropsExtraUnitsAndRecomputesTheMainRow()
    {
        var order = await Create(5);
        foreach (var unit in new[] { 1, 2 })
        {
            await SetUnitStage(order, unit, "GOT", "Done");
        }

        Assert.Equal(ProductionTaskStatus.InProgress, Stage(await client.GetOrder(order.Id), "GOT").Status);

        var resized = await DictionaryEditSupport.Read<OrderDto>(await Resize(order, 2));

        Assert.Equal([1, 2], resized.Units.Select(x => x.UnitNumber));
        Assert.Equal(ProductionTaskStatus.Done, Stage(resized, "GOT").Status);
        Assert.NotNull(Stage(resized, "GOT").CompletedAt);
        Assert.Equal(2, Stage(resized, "GOT").DoneCount);
    }

    [Fact]
    public async Task Quantity_FromTwoToOne_RemovesUnitsAndKeepsTheMainRow()
    {
        var order = await Create(2);
        await SetUnitStage(order, 1, "Sp", "Done");
        await SetUnitStage(order, 2, "Sp", "InProgress");

        var resized = await DictionaryEditSupport.Read<OrderDto>(await Resize(order, 1));

        Assert.Empty(resized.Units);
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(resized, "Sp").Status);
        Assert.Null(Stage(resized, "Sp").DoneCount);

        var after = await client.SetStageStatus(order.Id, Stage(order, "Sp").StageId, "Done");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    public async Task Quantity_ShrinkingNeverDeletesRowsAndRegrowingStartsRemovedUnitsFromScratch()
    {
        var order = await Create(5);
        foreach (var unit in new[] { 4, 5 })
        {
            await SetUnitStage(order, unit, "Sp", "Done");
        }

        await Resize(order, 3);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(2 * order.Stages.Count, await db.OrderUnitStages.CountAsync(x => x.OrderId == order.Id && x.RemovedAt != null));
            Assert.Equal(5 * order.Stages.Count, await db.OrderUnitStages.CountAsync(x => x.OrderId == order.Id));
        }

        var regrown = await DictionaryEditSupport.Read<OrderDto>(await Resize(order, 5));

        Assert.Equal(5, regrown.Units.Count);
        Assert.Equal(ProductionTaskStatus.Todo, UnitStage(regrown, 4, "Sp"));
        Assert.Equal(ProductionTaskStatus.Todo, UnitStage(regrown, 5, "Sp"));
        using var verification = factory.Services.CreateScope();
        var verificationDb = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(5 * order.Stages.Count, await verificationDb.OrderUnitStages.CountAsync(x => x.OrderId == order.Id));
        Assert.Equal(0, await verificationDb.OrderUnitStages.CountAsync(x => x.OrderId == order.Id && x.RemovedAt != null));
    }

    [Fact]
    public async Task Quantity_SameValueKeepsUnitStatuses()
    {
        var order = await Create(3);
        await SetUnitStage(order, 2, "Sp", "Done");

        var same = await DictionaryEditSupport.Read<OrderDto>(await Resize(order, 3));

        Assert.Equal(ProductionTaskStatus.Done, UnitStage(same, 2, "Sp"));
        Assert.Equal(ProductionTaskStatus.InProgress, Stage(same, "Sp").Status);
    }

    [Fact]
    public async Task FanTypeChange_AdjustsUnitPartsLikeTheMainRow()
    {
        var order = await Create(3);
        await client.SetUnitPartStatus(order.Id, 1, Part(order, "Ł").CuttingPartId, "Done");

        var changed = await DictionaryEditSupport.Read<OrderDto>(
            await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(await client.GetFanTypeId("WPM"), month: order.ProductionMonth, quantity: 3)));

        Assert.All([1, 2, 3], unit =>
        {
            Assert.Equal(ProductionTaskStatus.NotApplicable, UnitPart(changed, unit, "S"));
            Assert.Equal(ProductionTaskStatus.Todo, UnitPart(changed, unit, "TW2"));
        });
        Assert.Equal(ProductionTaskStatus.NotApplicable, Part(changed, "S").Status);
        Assert.Equal(ProductionTaskStatus.Todo, Part(changed, "TW2").Status);
        Assert.Equal(ProductionTaskStatus.Done, UnitPart(changed, 1, "Ł"));
        Assert.Equal(ProductionTaskStatus.InProgress, Part(changed, "Ł").Status);
    }

    [Fact]
    public async Task NewCuttingPart_IsAddedAsNotApplicableToEveryUnitOfExistingMultiUnitOrders()
    {
        var order = await Create(3);
        var partId = await client.CreatePart("UNITP");

        var reloaded = await client.GetOrder(order.Id);

        Assert.All([1, 2, 3], unit =>
            Assert.Equal(ProductionTaskStatus.NotApplicable, reloaded.Units.Single(x => x.UnitNumber == unit).CuttingParts.Single(x => x.CuttingPartId == partId).Status));
        Assert.Equal(ProductionTaskStatus.NotApplicable, reloaded.CuttingParts.Single(x => x.CuttingPartId == partId).Status);
    }

    [Fact]
    public async Task RemovedCuttingPart_StaysConsistentBetweenTheMainRowAndUnits()
    {
        var order = await Create(2);
        var partId = Part(order, "Ł").CuttingPartId;
        await client.SetUnitPartStatus(order.Id, 1, partId, "Done");
        await client.DeleteAsync($"/api/dictionaries/cutting-parts/{partId}");

        var reloaded = await client.GetOrder(order.Id);

        Assert.True(Part(reloaded, "Ł").IsRemoved);
        Assert.Equal(ProductionTaskStatus.Done, UnitPart(reloaded, 1, "Ł"));
        Assert.Equal(ProductionTaskStatus.InProgress, Part(reloaded, "Ł").Status);
    }

    [Fact]
    public async Task OrderCreatedAfterAPartWasRemoved_DoesNotShowItInUnits()
    {
        var partId = await client.CreatePart("UNITR");
        await client.DeleteAsync($"/api/dictionaries/cutting-parts/{partId}");

        var order = await Create(2);

        Assert.DoesNotContain(order.CuttingParts, x => x.CuttingPartId == partId);
        Assert.All(order.Units, unit => Assert.DoesNotContain(unit.CuttingParts, x => x.CuttingPartId == partId));
    }
}
