using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class OrderCarryOverTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClientAt(2050, 1, 15);

    private async Task<int> CreateOrder(string month)
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: month));
        return order.Id;
    }

    private async Task SetGot(int orderId, ProductionTaskStatus status, DateTime? completedAt)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stage = await db.OrderStages.SingleAsync(x => x.OrderId == orderId && x.ProductionStage.Code == "GOT");
        stage.Status = status;
        stage.CompletedAt = completedAt;
        await db.SaveChangesAsync();
    }

    private async Task SetShipping(int orderId, DateTime? readyAt = null, DateTime? paidAt = null, DateTime? shippedAt = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await db.Orders.SingleAsync(x => x.Id == orderId);
        order.ReadyToShipAt = readyAt;
        order.PaidAt = paidAt;
        order.ShippedAt = shippedAt;
        await db.SaveChangesAsync();
    }

    private Task SetShipped(int orderId, DateTime shippedAt) => SetShipping(orderId, shippedAt, shippedAt, shippedAt);

    private async Task<List<int>> Ids(string query) => (await client.GetOrders(query)).Select(x => x.Id).ToList();

    private static DateTime Utc(int year, int month, int day) => new(year, month, day, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task CarryOver_ShowsUnfinishedOrdersFromEarlierMonthsBeforeTheMonthsOwn()
    {
        var january = await CreateOrder("2031-01");
        var february = await CreateOrder("2031-02");

        Assert.Equal([january, february], await Ids("?month=2031-02&includeCarryOver=true"));
        Assert.Equal([february], await Ids("?month=2031-02"));
        Assert.Equal([january], await Ids("?month=2031-01&includeCarryOver=true"));
    }

    [Fact]
    public async Task CarryOver_DoesNotShowOrdersFromLaterMonths()
    {
        var march = await CreateOrder("2031-03");

        Assert.DoesNotContain(march, await Ids("?month=2031-02&includeCarryOver=true"));
        Assert.Contains(march, await Ids("?month=2031-04&includeCarryOver=true"));
    }

    [Fact]
    public async Task CarryOver_HidesOrdersShippedBeforeTheMonthStarted()
    {
        var order = await CreateOrder("2031-05");
        await SetShipped(order, Utc(2031, 5, 20));

        Assert.Contains(order, await Ids("?month=2031-05&includeCarryOver=true"));
        Assert.DoesNotContain(order, await Ids("?month=2031-06&includeCarryOver=true"));
    }

    [Fact]
    public async Task CarryOver_KeepsOrdersShippedDuringTheMonthAndHidesThemInTheNextOne()
    {
        var order = await CreateOrder("2031-07");
        await SetShipped(order, Utc(2031, 8, 10));

        Assert.Contains(order, await Ids("?month=2031-08&includeCarryOver=true"));
        Assert.DoesNotContain(order, await Ids("?month=2031-09&includeCarryOver=true"));
    }

    [Fact]
    public async Task CarryOver_KeepsReadyToShipOrdersButNotPaidOnes()
    {
        var ready = await CreateOrder("2031-10");
        var paid = await CreateOrder("2031-10");
        await SetShipping(ready, readyAt: Utc(2031, 10, 5));
        await SetShipping(paid, readyAt: Utc(2031, 10, 5), paidAt: Utc(2031, 10, 6));

        var ids = await Ids("?month=2031-12&includeCarryOver=true");

        Assert.Contains(ready, ids);
        Assert.DoesNotContain(paid, ids);
        Assert.Contains(paid, await Ids("?month=2031-10&includeCarryOver=true"));
    }

    [Theory]
    [InlineData(ProductionTaskStatus.Todo)]
    [InlineData(ProductionTaskStatus.InProgress)]
    [InlineData(ProductionTaskStatus.Done)]
    [InlineData(ProductionTaskStatus.NotApplicable)]
    public async Task CarryOver_KeepsNotShippedOrdersWhateverTheirGotStatus(ProductionTaskStatus gotStatus)
    {
        var order = await CreateOrder("2032-01");
        await SetGot(order, gotStatus, null);

        Assert.Contains(order, await Ids("?month=2032-03&includeCarryOver=true"));
    }

    [Fact]
    public async Task CarryOver_StillAppliesHideDoneFilter()
    {
        var ready = await CreateOrder("2032-04");
        await SetGot(ready, ProductionTaskStatus.Done, Utc(2032, 5, 10));

        var visible = await Ids("?month=2032-05&includeCarryOver=true");
        var hidingDone = await Ids("?month=2032-05&includeCarryOver=true&hideDone=true");

        Assert.Contains(ready, visible);
        Assert.DoesNotContain(ready, hidingDone);
    }

    [Fact]
    public async Task CarryOver_WithoutMonth_ReturnsEveryMonth()
    {
        var first = await CreateOrder("2033-01");
        var second = await CreateOrder("2033-02");

        var ids = await Ids("?includeCarryOver=true");

        Assert.Contains(first, ids);
        Assert.Contains(second, ids);
    }

    [Fact]
    public void StartOfMonthUtc_UsesMidnightInTheCompanyTimeZone()
    {
        var hasWarsaw = TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Warsaw", out _);

        var winter = MonthBoundary.StartOfMonthUtc("2031-02");
        var summer = MonthBoundary.StartOfMonthUtc("2031-07");

        Assert.Equal(hasWarsaw ? new DateTime(2031, 1, 31, 23, 0, 0, DateTimeKind.Utc) : new DateTime(2031, 2, 1, 0, 0, 0, DateTimeKind.Utc), winter);
        Assert.Equal(hasWarsaw ? new DateTime(2031, 6, 30, 22, 0, 0, DateTimeKind.Utc) : new DateTime(2031, 7, 1, 0, 0, 0, DateTimeKind.Utc), summer);
    }
}
