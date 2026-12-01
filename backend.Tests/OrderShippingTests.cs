using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;

namespace Backend.Tests;

public class OrderShippingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();
    private static int counter;

    private static string FutureMonth() => $"2041-{Interlocked.Increment(ref counter) % 12 + 1:00}";

    private async Task<OrderDto> Create(int quantity = 1, string? month = null) =>
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: month ?? FutureMonth(), quantity: quantity));

    private Task<HttpResponseMessage> Ship(int orderId, string status) =>
        client.PatchAsJsonAsync($"/api/orders/{orderId}/shipping", new { status });

    private async Task<OrderDto> ShipOk(int orderId, string status)
    {
        var response = await Ship(orderId, status);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await DictionaryEditSupport.Read<OrderDto>(response);
    }

    private async Task FinishGot(OrderDto order)
    {
        var response = await client.SetStageStatus(order.Id, order.Stages.Single(x => x.Code == "GOT").StageId, "Done");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<OrderDto> ReadyOrder()
    {
        var order = await Create();
        await FinishGot(order);
        return order;
    }

    [Fact]
    public async Task NewOrder_HasNoShippingStatusAndCanBeDeleted()
    {
        var order = await Create();

        Assert.Equal(ShippingStatus.None, order.ShippingStatus);
        Assert.Null(order.ReadyToShipAt);
        Assert.Null(order.PaidAt);
        Assert.Null(order.ShippedAt);
        Assert.True(order.CanDelete);
    }

    [Fact]
    public async Task Shipping_GoesThroughReadyToShipPaidAndShippedInOrderRememberingEachMoment()
    {
        var order = await ReadyOrder();

        var ready = await ShipOk(order.Id, "ReadyToShip");
        Assert.Equal(ShippingStatus.ReadyToShip, ready.ShippingStatus);
        Assert.NotNull(ready.ReadyToShipAt);
        Assert.Null(ready.PaidAt);

        var paid = await ShipOk(order.Id, "Paid");
        Assert.Equal(ShippingStatus.Paid, paid.ShippingStatus);
        Assert.NotNull(paid.PaidAt);
        Assert.Equal(ready.ReadyToShipAt, paid.ReadyToShipAt);

        var shipped = await ShipOk(order.Id, "Shipped");
        Assert.Equal(ShippingStatus.Shipped, shipped.ShippingStatus);
        Assert.NotNull(shipped.ShippedAt);
        Assert.Equal(DateTimeKind.Utc, shipped.ShippedAt.Value.Kind);
        Assert.Equal(ShippingStatus.Shipped, (await client.GetOrder(order.Id)).ShippingStatus);
    }

    [Fact]
    public async Task Shipping_CannotSkipStepsOrStartBeforeTheFinalStageIsDone()
    {
        var notReady = await Create();
        var ready = await ReadyOrder();

        var early = await Ship(notReady.Id, "ReadyToShip");
        var skipPaid = await Ship(ready.Id, "Paid");
        var skipShipped = await Ship(ready.Id, "Shipped");
        await ShipOk(ready.Id, "ReadyToShip");
        var skipToShipped = await Ship(ready.Id, "Shipped");
        var same = await Ship(ready.Id, "ReadyToShip");

        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Contains("GOT", await DictionaryEditSupport.Detail(early));
        Assert.All([skipPaid, skipShipped, skipToShipped, same], response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        Assert.Contains("po kolei", await DictionaryEditSupport.Detail(skipToShipped));
        Assert.Equal(ShippingStatus.None, (await client.GetOrder(notReady.Id)).ShippingStatus);
    }

    [Fact]
    public async Task Shipping_ValidatesStatusAndOrder()
    {
        var order = await ReadyOrder();

        await OrdersTestSupport.AssertValidationError(await client.PatchAsJsonAsync($"/api/orders/{order.Id}/shipping", new { }), "status");
        await OrdersTestSupport.AssertValidationError(await Ship(order.Id, "7"), "status");
        Assert.Equal(HttpStatusCode.NotFound, (await Ship(999999, "ReadyToShip")).StatusCode);
    }

    [Fact]
    public async Task Shipping_CanBeStepBackOneStepAtATimeClearingTheMoment()
    {
        var order = await ReadyOrder();
        await ShipOk(order.Id, "ReadyToShip");
        await ShipOk(order.Id, "Paid");
        await ShipOk(order.Id, "Shipped");

        var paid = await ShipOk(order.Id, "Paid");
        Assert.Equal(ShippingStatus.Paid, paid.ShippingStatus);
        Assert.Null(paid.ShippedAt);
        Assert.NotNull(paid.PaidAt);

        var ready = await ShipOk(order.Id, "ReadyToShip");
        Assert.Null(ready.PaidAt);
        Assert.NotNull(ready.ReadyToShipAt);

        var none = await ShipOk(order.Id, "None");
        Assert.Equal(ShippingStatus.None, none.ShippingStatus);
        Assert.Null(none.ReadyToShipAt);
        Assert.Equal(HttpStatusCode.Conflict, (await Ship(order.Id, "None")).StatusCode);
    }

    [Fact]
    public async Task OrderInShipping_IsLockedAgainstStatusChangesAndEditsUntilSteppedBack()
    {
        var order = await ReadyOrder();
        var stageId = order.Stages.Single(x => x.Code == "W").StageId;
        var partId = order.CuttingParts.First().CuttingPartId;
        await ShipOk(order.Id, "ReadyToShip");

        var stage = await client.SetStageStatus(order.Id, stageId, "InProgress");
        var part = await client.SetPartStatus(order.Id, partId, "InProgress");
        var edit = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(order.FanTypeId, month: order.ProductionMonth, company: "Inna"));

        Assert.All([stage, part, edit], response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        Assert.Contains("Cofnij", await DictionaryEditSupport.Detail(stage));

        await ShipOk(order.Id, "None");

        Assert.Equal(HttpStatusCode.OK, (await client.SetStageStatus(order.Id, stageId, "InProgress")).StatusCode);
        var editAgain = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(order.FanTypeId, month: order.ProductionMonth, company: "Inna"));
        Assert.Equal(HttpStatusCode.OK, editAgain.StatusCode);
    }

    [Fact]
    public async Task UnitUpdates_AreLockedWhileOrderIsInShipping()
    {
        var order = await Create(quantity: 2);
        await FinishGot(order);
        await ShipOk(order.Id, "ReadyToShip");

        var response = await client.SetUnitStageStatus(order.Id, 1, order.Stages.Single(x => x.Code == "W").StageId, "Done");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_IsBlockedForOrdersWithAnyDoneStage()
    {
        var order = await Create();
        await client.SetStageStatus(order.Id, order.Stages.Single(x => x.Code == "W").StageId, "Done");

        var reloaded = await client.GetOrder(order.Id);
        var response = await client.DeleteAsync($"/api/orders/{order.Id}");

        Assert.False(reloaded.CanDelete);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("wykonane", await DictionaryEditSupport.Detail(response));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/orders/{order.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_IsBlockedForOrdersWithAnyDoneCuttingPart()
    {
        var order = await Create();
        await client.SetPartStatus(order.Id, order.CuttingParts.First(x => x.Status == ProductionTaskStatus.Todo).CuttingPartId, "Done");

        Assert.False((await client.GetOrder(order.Id)).CanDelete);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/orders/{order.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_IsBlockedWhenOnlyOneUnitHasADoneStage()
    {
        var order = await Create(quantity: 3);
        await client.SetUnitStageStatus(order.Id, 2, order.Stages.Single(x => x.Code == "W").StageId, "Done");

        var reloaded = await client.GetOrder(order.Id);

        Assert.False(reloaded.CanDelete);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/orders/{order.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_BecomesPossibleAgainAfterDoneStatusesAreReverted()
    {
        var order = await Create();
        var stageId = order.Stages.Single(x => x.Code == "W").StageId;
        await client.SetStageStatus(order.Id, stageId, "Done");
        await client.SetStageStatus(order.Id, stageId, "Todo");

        Assert.True((await client.GetOrder(order.Id)).CanDelete);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/orders/{order.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_IsBlockedForOrdersInShipping()
    {
        var order = await ReadyOrder();
        await ShipOk(order.Id, "ReadyToShip");

        var response = await client.DeleteAsync($"/api/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("wysyłki", await DictionaryEditSupport.Detail(response));
    }

    [Fact]
    public async Task Delete_IsBlockedForOrdersCarriedOverFromAnEarlierMonth()
    {
        var order = await Create(month: "2020-03");

        var reloaded = await client.GetOrder(order.Id);
        var response = await client.DeleteAsync($"/api/orders/{order.Id}");

        Assert.False(reloaded.CanDelete);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("poprzedniego miesiąca", await DictionaryEditSupport.Detail(response));
    }

    [Fact]
    public async Task Delete_IsAllowedForFreshOrdersInTheCurrentMonth()
    {
        var order = await Create(month: MonthBoundary.CurrentMonth());

        Assert.True(order.CanDelete);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/orders/{order.Id}")).StatusCode);
    }
}
