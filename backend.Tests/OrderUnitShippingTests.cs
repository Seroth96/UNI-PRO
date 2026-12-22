using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class OrderUnitShippingTests : IClassFixture<LockedMonthsApiFactory>
{
    private readonly LockedMonthsApiFactory factory;
    private readonly HttpClient client;

    public OrderUnitShippingTests(LockedMonthsApiFactory factory)
    {
        this.factory = factory;
        factory.Clock.Set(2026, 12, 15);
        client = factory.CreateClient();
    }

    private async Task<OrderDto> Create(int quantity, string month = "2026-12") =>
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: month, quantity: quantity));

    private Task<HttpResponseMessage> Ship(int orderId, int unit, string status, string? month = null) =>
        client.PatchAsJsonAsync($"/api/orders/{orderId}/units/{unit}/shipping", new { status, month });

    private async Task<OrderDto> ShipOk(int orderId, int unit, string status)
    {
        var response = await Ship(orderId, unit, status);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await DictionaryEditSupport.Read<OrderDto>(response);
    }

    private async Task FinishUnitGot(OrderDto order, int unit)
    {
        var got = order.Stages.Single(x => x.Code == "GOT");
        Assert.Equal(HttpStatusCode.OK, (await client.SetUnitStageStatus(order.Id, unit, got.StageId, "Done")).StatusCode);
    }

    private async Task<OrderDto> ReadyUnits(int quantity, string month = "2026-12")
    {
        var order = await Create(quantity, month);
        for (var unit = 1; unit <= quantity; unit++)
        {
            await FinishUnitGot(order, unit);
        }

        return order;
    }

    private static ShippingStatus UnitStatus(OrderDto order, int unit) => order.Units.Single(x => x.UnitNumber == unit).ShippingStatus;

    private static async Task AssertConflict(HttpResponseMessage response, string? detail = null)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        if (detail is not null)
        {
            Assert.Equal(detail, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        }
    }

    private async Task<List<int>> Ids(string month) =>
        (await client.GetOrders($"?month={month}&includeCarryOver=true")).Select(x => x.Id).ToList();

    private async Task WithDb(Func<AppDbContext, Task> action)
    {
        using var scope = factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    [Fact]
    public async Task OneUnitGoesToShippingWhileTheOrderStaysWithoutStatus()
    {
        var order = await Create(3);
        await FinishUnitGot(order, 2);

        var ready = await ShipOk(order.Id, 2, "ReadyToShip");

        Assert.Equal(ShippingStatus.ReadyToShip, UnitStatus(ready, 2));
        Assert.Equal(ShippingStatus.None, UnitStatus(ready, 1));
        Assert.Equal(ShippingStatus.None, UnitStatus(ready, 3));
        Assert.Equal(ShippingStatus.None, ready.ShippingStatus);
        Assert.Null(ready.ReadyToShipAt);
    }

    [Fact]
    public async Task UnitWithoutFinishedGotCannotGoToShipping()
    {
        var order = await Create(3);
        await FinishUnitGot(order, 1);

        await AssertConflict(await Ship(order.Id, 2, "ReadyToShip"), "Najpierw oznacz etap GOT jako gotowy.");
    }

    [Fact]
    public async Task UnitShippingMovesOneStepAtATimeAndCanBeWithdrawn()
    {
        var order = await ReadyUnits(2);

        await AssertConflict(await Ship(order.Id, 1, "Paid"));
        await ShipOk(order.Id, 1, "ReadyToShip");
        await ShipOk(order.Id, 1, "Paid");
        await ShipOk(order.Id, 1, "Shipped");
        var back = await ShipOk(order.Id, 1, "Paid");

        Assert.Equal(ShippingStatus.Paid, UnitStatus(back, 1));
        await AssertConflict(await Ship(order.Id, 1, "None"));
    }

    [Fact]
    public async Task UnitShippingReturnsNotFoundForSingleUnitOrdersAndUnknownUnits()
    {
        var single = await Create(1);
        var multi = await ReadyUnits(3);

        Assert.Equal(HttpStatusCode.NotFound, (await Ship(single.Id, 1, "ReadyToShip")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Ship(multi.Id, 4, "ReadyToShip")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Ship(multi.Id, 0, "ReadyToShip")).StatusCode);
    }

    [Fact]
    public async Task UnitShippingRespectsTheMonthParameterAndTheMonthLock()
    {
        var order = await ReadyUnits(2);

        Assert.Equal(HttpStatusCode.BadRequest, (await Ship(order.Id, 1, "ReadyToShip", "2027-01")).StatusCode);
        await AssertConflict(await Ship(order.Id, 1, "ReadyToShip", "2026-09"), MonthLock.Message);

        var stamped = await Ship(order.Id, 1, "ReadyToShip", "2026-11");
        Assert.Equal(HttpStatusCode.OK, stamped.StatusCode);
        await WithDb(async db =>
        {
            var row = await db.OrderUnitShippings.SingleAsync(x => x.OrderId == order.Id && x.UnitNumber == 1);
            Assert.Equal(MonthBoundary.EndOfMonthUtc("2026-11"), row.ReadyToShipAt);
        });
    }

    [Fact]
    public async Task MainRowGetsAStageOnlyWhenEveryUnitReachedItAndCarriesOverUntilThen()
    {
        var order = await ReadyUnits(3, "2026-11");
        foreach (var unit in new[] { 1, 2 })
        {
            await ShipOk(order.Id, unit, "ReadyToShip");
            await ShipOk(order.Id, unit, "Paid");
        }

        var partial = await client.GetOrder(order.Id);
        Assert.Null(partial.PaidAt);
        Assert.Null(partial.ReadyToShipAt);
        Assert.Equal(ShippingStatus.None, partial.ShippingStatus);
        Assert.Contains(order.Id, await Ids("2026-12"));

        await ShipOk(order.Id, 3, "ReadyToShip");
        var done = await ShipOk(order.Id, 3, "Paid");

        Assert.Equal(ShippingStatus.Paid, done.ShippingStatus);
        Assert.NotNull(done.PaidAt);
        Assert.NotNull(done.ReadyToShipAt);
        Assert.Contains(order.Id, await Ids("2026-12"));
        await WithDb(async db =>
        {
            var rows = await db.OrderUnitShippings.Where(x => x.OrderId == order.Id).ToListAsync();
            Assert.Equal(rows.Max(x => x.PaidAt), (await db.Orders.SingleAsync(x => x.Id == order.Id)).PaidAt);
        });
    }

    [Fact]
    public async Task UnitInShippingIsLockedButOtherUnitsStayEditable()
    {
        var order = await ReadyUnits(3);
        await ShipOk(order.Id, 2, "ReadyToShip");
        var stage = order.Stages.First(x => x.Code != "GOT");
        var part = order.CuttingParts.First();

        await AssertConflict(await client.SetUnitStageStatus(order.Id, 2, stage.StageId, "Done"), OrderShipping.UnitLockedMessage);
        await AssertConflict(await client.SetUnitPartStatus(order.Id, 2, part.CuttingPartId, "Done"), OrderShipping.UnitLockedMessage);
        Assert.Equal(HttpStatusCode.OK, (await client.SetUnitStageStatus(order.Id, 1, stage.StageId, "Done")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SetUnitStageStatus(order.Id, 3, stage.StageId, "InProgress")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SetUnitPartStatus(order.Id, 3, part.CuttingPartId, "Done")).StatusCode);
    }

    [Fact]
    public async Task MainRowStageAndPartChangesAreRefusedWhenAnyUnitIsInShipping()
    {
        var order = await ReadyUnits(3);
        await ShipOk(order.Id, 2, "ReadyToShip");
        var stage = order.Stages.First(x => x.Code != "GOT");

        await AssertConflict(await client.SetStageStatus(order.Id, stage.StageId, "Done"), OrderShipping.PartialLockedMessage);
        await AssertConflict(await client.SetPartStatus(order.Id, order.CuttingParts.First().CuttingPartId, "Done"), OrderShipping.PartialLockedMessage);
        var after = await client.GetOrder(order.Id);
        Assert.All(after.Units, unit => Assert.Equal(ProductionTaskStatus.Todo, unit.Stages.Single(x => x.StageId == stage.StageId).Status));
    }

    [Fact]
    public async Task ShrinkingBelowAUnitInShippingIsRefusedAndGrowingAddsUnitsWithoutShipping()
    {
        var order = await ReadyUnits(3);
        await ShipOk(order.Id, 3, "ReadyToShip");
        var shrink = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(order.FanTypeId, month: order.ProductionMonth, quantity: 2));
        await AssertConflict(shrink);

        var grow = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(order.FanTypeId, month: order.ProductionMonth, quantity: 4));
        Assert.Equal(HttpStatusCode.OK, grow.StatusCode);
        var grown = await DictionaryEditSupport.Read<OrderDto>(grow);
        Assert.Equal(ShippingStatus.None, UnitStatus(grown, 4));
        Assert.Equal(ShippingStatus.ReadyToShip, UnitStatus(grown, 3));
        Assert.Equal(ProductionTaskStatus.Todo, grown.Units[3].Stages.Single(x => x.StageId == order.Stages.Single(s => s.Code == "GOT").StageId).Status);
        Assert.Null(grown.ReadyToShipAt);
    }

    [Fact]
    public async Task ShrinkingToOneUnitTakesOverTheShippingOfUnitOne()
    {
        var order = await ReadyUnits(3);
        await ShipOk(order.Id, 1, "ReadyToShip");
        await ShipOk(order.Id, 1, "Paid");

        var response = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(order.FanTypeId, month: order.ProductionMonth, quantity: 1));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var shrunk = await DictionaryEditSupport.Read<OrderDto>(response);
        Assert.Equal(ShippingStatus.Paid, shrunk.ShippingStatus);
        Assert.NotNull(shrunk.PaidAt);
        Assert.Empty(shrunk.Units);
        await WithDb(async db => Assert.All(await db.OrderUnitShippings.Where(x => x.OrderId == order.Id).ToListAsync(), row => Assert.NotNull(row.RemovedAt)));
    }

    [Fact]
    public async Task ChangingTheFanTypeIsRefusedWhileAUnitIsInShippingButOtherEditsPass()
    {
        var order = await ReadyUnits(2);
        await ShipOk(order.Id, 1, "ReadyToShip");

        var otherType = await client.GetFanTypeId("WPM");
        await AssertConflict(await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(otherType, month: order.ProductionMonth, quantity: 2)));
        var edit = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(order.FanTypeId, month: order.ProductionMonth, quantity: 2, company: "INNA"));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
    }

    [Fact]
    public async Task OrderWithAUnitInShippingCannotBeDeleted()
    {
        var order = await ReadyUnits(2);
        var shipped = await ShipOk(order.Id, 1, "ReadyToShip");

        Assert.False(shipped.CanDelete);
        await AssertConflict(await client.DeleteAsync($"/api/orders/{order.Id}"));
    }

    [Fact]
    public async Task OldOrderWithoutUnitRowsInheritsItsShippingAndMaterializesOnFirstUnitChange()
    {
        var order = await ReadyUnits(3);
        var paidAt = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        await WithDb(async db =>
        {
            var entity = await db.Orders.SingleAsync(x => x.Id == order.Id);
            entity.ReadyToShipAt = paidAt;
            entity.PaidAt = paidAt;
            await db.SaveChangesAsync();
        });

        var inherited = await client.GetOrder(order.Id);
        Assert.All(inherited.Units, unit => Assert.Equal(ShippingStatus.Paid, unit.ShippingStatus));
        await WithDb(async db => Assert.Empty(await db.OrderUnitShippings.Where(x => x.OrderId == order.Id).ToListAsync()));

        var changed = await ShipOk(order.Id, 1, "ReadyToShip");

        Assert.Equal(ShippingStatus.ReadyToShip, UnitStatus(changed, 1));
        Assert.Equal(ShippingStatus.Paid, UnitStatus(changed, 2));
        Assert.Equal(ShippingStatus.Paid, UnitStatus(changed, 3));
        Assert.Null(changed.PaidAt);
        Assert.Equal(paidAt, changed.ReadyToShipAt);
        await WithDb(async db => Assert.Equal(3, await db.OrderUnitShippings.CountAsync(x => x.OrderId == order.Id)));
    }

    [Fact]
    public async Task WholeOrderShippingNeedsEqualUnitStatesAndMovesAllUnits()
    {
        var order = await ReadyUnits(2);
        await ShipOk(order.Id, 1, "ReadyToShip");

        var mixed = await client.PatchAsJsonAsync($"/api/orders/{order.Id}/shipping", new { status = "ReadyToShip" });
        await AssertConflict(mixed, OrderShipping.MixedStatesMessage);

        await ShipOk(order.Id, 2, "ReadyToShip");
        var response = await client.PatchAsJsonAsync($"/api/orders/{order.Id}/shipping", new { status = "Paid" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paid = await DictionaryEditSupport.Read<OrderDto>(response);
        Assert.Equal(ShippingStatus.Paid, paid.ShippingStatus);
        Assert.All(paid.Units, unit => Assert.Equal(ShippingStatus.Paid, unit.ShippingStatus));
    }
}
