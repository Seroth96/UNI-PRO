using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class OrderCarryOverTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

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
    public async Task CarryOver_HidesOrdersMarkedReadyBeforeTheMonthStarted()
    {
        var order = await CreateOrder("2031-05");
        await SetGot(order, ProductionTaskStatus.Done, Utc(2031, 5, 20));

        Assert.Contains(order, await Ids("?month=2031-05&includeCarryOver=true"));
        Assert.DoesNotContain(order, await Ids("?month=2031-06&includeCarryOver=true"));
    }

    [Fact]
    public async Task CarryOver_KeepsOrdersMarkedReadyDuringTheMonthAndHidesThemInTheNextOne()
    {
        var order = await CreateOrder("2031-07");
        await SetGot(order, ProductionTaskStatus.Done, Utc(2031, 8, 10));

        Assert.Contains(order, await Ids("?month=2031-08&includeCarryOver=true"));
        Assert.DoesNotContain(order, await Ids("?month=2031-09&includeCarryOver=true"));
    }

    [Fact]
    public async Task CarryOver_TreatsReadyOrdersWithoutRecordedDateAsFinishedEarlier()
    {
        var order = await CreateOrder("2031-10");
        await SetGot(order, ProductionTaskStatus.Done, null);

        Assert.DoesNotContain(order, await Ids("?month=2031-11&includeCarryOver=true"));
        Assert.Contains(order, await Ids("?month=2031-10&includeCarryOver=true"));
    }

    [Theory]
    [InlineData(ProductionTaskStatus.Todo)]
    [InlineData(ProductionTaskStatus.InProgress)]
    [InlineData(ProductionTaskStatus.NotApplicable)]
    public async Task CarryOver_KeepsOrdersWhoseGotIsNotDone(ProductionTaskStatus gotStatus)
    {
        var order = await CreateOrder("2032-01");
        await SetGot(order, gotStatus, null);

        Assert.Contains(order, await Ids("?month=2032-03&includeCarryOver=true"));
    }

    [Fact]
    public async Task CarryOver_StillAppliesArchiveAndHideDoneFilters()
    {
        var archived = await CreateOrder("2032-04");
        var ready = await CreateOrder("2032-04");
        await SetGot(ready, ProductionTaskStatus.Done, Utc(2032, 5, 10));
        var fanTypeId = await client.GetFanTypeId("WP");
        await client.PutAsJsonAsync($"/api/orders/{archived}", OrdersTestSupport.OrderBody(fanTypeId, month: "2032-04", isArchived: true));

        var visible = await Ids("?month=2032-05&includeCarryOver=true");
        var withArchived = await Ids("?month=2032-05&includeCarryOver=true&includeArchived=true");
        var hidingDone = await Ids("?month=2032-05&includeCarryOver=true&hideDone=true");

        Assert.Contains(ready, visible);
        Assert.DoesNotContain(archived, visible);
        Assert.Contains(archived, withArchived);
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
