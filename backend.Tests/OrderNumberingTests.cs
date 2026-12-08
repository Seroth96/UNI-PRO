using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class OrderNumberingTests : IDisposable
{
    private readonly ApiFactory factory = new();
    private readonly HttpClient client;

    public OrderNumberingTests() => client = factory.CreateClient();

    public void Dispose()
    {
        client.Dispose();
        factory.Dispose();
    }

    private async Task<OrderDto> Create(string month, string deadline, string company = "KLIENT-A") =>
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: month, deadline: deadline, company: company));

    private async Task<List<OrderDto>> Table(string month) => await client.GetOrders($"?month={month}&includeCarryOver=true");

    private async Task Edit(int id, Action<Order> change)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await db.Orders.SingleAsync(x => x.Id == id);
        change(order);
        await db.SaveChangesAsync();
    }

    private static void Pay(Order order, DateTime? at)
    {
        order.ReadyToShipAt = at;
        order.PaidAt = at;
        order.ShippedAt = at;
    }

    private async Task<Order> Stored(int id)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Orders.AsNoTracking().SingleAsync(x => x.Id == id);
    }

    [Fact]
    public async Task NewOrders_GetIncrementingNumbersRegardlessOfDeadline()
    {
        factory.Clock.Set(2051, 3, 10);
        var late = await Create("2051-03", "2051-03-30");
        var early = await Create("2051-03", "2051-03-02");
        var middle = await Create("2051-03", "2051-03-15");

        var orders = await Table("2051-03");

        Assert.Equal([late.Id, early.Id, middle.Id], orders.Select(x => x.Id));
        Assert.Equal([1, 2, 3], orders.Select(x => x.OrderNumber));
    }

    [Fact]
    public async Task Rollover_RenumbersCarriedOrdersByDeadlineOnlyWhenTheNewMonthStarts()
    {
        factory.Clock.Set(2051, 11, 20);
        var late = await Create("2051-11", "2051-12-30");
        var early = await Create("2051-11", "2051-12-02");
        var middle = await Create("2051-11", "2051-12-15");
        factory.Clock.Set(2051, 11, 28);
        Assert.Equal([1, 2, 3], (await Table("2051-11")).Select(x => x.OrderNumber));

        factory.Clock.Set(2051, 12, 1);
        var december = await Table("2051-12");

        Assert.Equal([early.Id, middle.Id, late.Id], december.Select(x => x.Id));
        Assert.Equal([1, 2, 3], december.Select(x => x.OrderNumber));
        Assert.Equal("2051-12", (await Stored(late.Id)).NumberedMonth);
    }

    [Fact]
    public async Task Rollover_IsIdempotentAndEditingTheDeadlineDoesNotRenumber()
    {
        factory.Clock.Set(2052, 1, 20);
        var first = await Create("2052-01", "2052-02-20");
        var second = await Create("2052-01", "2052-02-10");
        factory.Clock.Set(2052, 2, 1);
        var before = (await Table("2052-02")).Select(x => (x.Id, x.OrderNumber)).ToList();
        Assert.Equal([(second.Id, 1), (first.Id, 2)], before);

        var body = OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2052-01", deadline: "2052-02-01", orderNumber: null);
        var response = await client.PutAsJsonAsync($"/api/orders/{first.Id}", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var after = (await Table("2052-02")).Select(x => (x.Id, x.OrderNumber)).ToList();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Rollover_SkipsOrdersShippedBeforeTheMonthAndKeepsOnesShippedInIt()
    {
        factory.Clock.Set(2052, 5, 20);
        var shippedEarlier = await Create("2052-05", "2052-05-01");
        var open = await Create("2052-05", "2052-05-02");
        var shippedInJune = await Create("2052-05", "2052-05-03");
        await Edit(shippedEarlier.Id, x => Pay(x, new DateTime(2052, 5, 25, 10, 0, 0, DateTimeKind.Utc)));
        await Edit(shippedInJune.Id, x => Pay(x, new DateTime(2052, 6, 5, 10, 0, 0, DateTimeKind.Utc)));

        factory.Clock.Set(2052, 6, 10);
        var june = await Table("2052-06");

        Assert.Equal([open.Id, shippedInJune.Id], june.Select(x => x.Id));
        Assert.Equal([1, 2], june.Select(x => x.OrderNumber));
        Assert.Equal("2052-05", (await Stored(shippedEarlier.Id)).NumberedMonth);
        Assert.Equal(1, (await Stored(shippedEarlier.Id)).OrderNumber);
    }

    [Fact]
    public async Task NewOrderAfterRollover_ContinuesAfterTheLastCarriedNumberIgnoringItsDeadline()
    {
        factory.Clock.Set(2052, 7, 20);
        await Create("2052-07", "2052-08-10");
        await Create("2052-07", "2052-08-20");
        factory.Clock.Set(2052, 8, 1);

        var added = await Create("2052-08", "2052-08-01");

        Assert.Equal(3, added.OrderNumber);
        var table = await Table("2052-08");
        Assert.Equal(added.Id, table[^1].Id);
        Assert.Equal([1, 2, 3], table.Select(x => x.OrderNumber));
    }

    [Fact]
    public async Task CreatingAnOrder_TriggersTheRolloverBeforeNumbering()
    {
        factory.Clock.Set(2052, 9, 20);
        var carried = await Create("2052-09", "2052-10-20");
        factory.Clock.Set(2052, 10, 2);

        var added = await Create("2052-10", "2052-10-01");

        Assert.Equal(2, added.OrderNumber);
        Assert.Equal(1, (await client.GetOrder(carried.Id)).OrderNumber);
    }

    [Fact]
    public async Task Delete_DoesNotRenumberAndRestoreKeepsTheNumberWhenFree()
    {
        factory.Clock.Set(2052, 11, 5);
        var first = await Create("2052-11", "2052-11-10");
        var second = await Create("2052-11", "2052-11-11");
        var third = await Create("2052-11", "2052-11-12");

        await client.DeleteAsync($"/api/orders/{second.Id}");
        Assert.Equal([1, 3], (await Table("2052-11")).Select(x => x.OrderNumber));

        var restored = await (await client.PostAsync($"/api/orders/{second.Id}/restore", null)).Content.ReadFromJsonAsync<OrderDto>(OrdersTestSupport.Json);

        Assert.Equal(2, restored!.OrderNumber);
        Assert.Equal([first.Id, second.Id, third.Id], (await Table("2052-11")).Select(x => x.Id));
    }

    [Fact]
    public async Task Restore_GivesTheNextNumberWhenTheOldOneIsTaken()
    {
        factory.Clock.Set(2053, 1, 5);
        await Create("2053-01", "2053-01-10");
        var last = await Create("2053-01", "2053-01-11");
        await client.DeleteAsync($"/api/orders/{last.Id}");
        var replacement = await Create("2053-01", "2053-01-12");
        Assert.Equal(last.OrderNumber, replacement.OrderNumber);

        var restored = await (await client.PostAsync($"/api/orders/{last.Id}/restore", null)).Content.ReadFromJsonAsync<OrderDto>(OrdersTestSupport.Json);

        Assert.Equal(3, restored!.OrderNumber);
    }

    [Fact]
    public async Task Restore_OfAnOrderRemovedBeforeTheRolloverJoinsTheCurrentMonthAtTheEnd()
    {
        factory.Clock.Set(2053, 2, 5);
        var removed = await Create("2053-02", "2053-02-20");
        var kept = await Create("2053-02", "2053-03-05");
        await client.DeleteAsync($"/api/orders/{removed.Id}");

        factory.Clock.Set(2053, 3, 2);
        Assert.Equal([kept.Id], (await Table("2053-03")).Select(x => x.Id));
        var restored = await (await client.PostAsync($"/api/orders/{removed.Id}/restore", null)).Content.ReadFromJsonAsync<OrderDto>(OrdersTestSupport.Json);

        Assert.Equal(2, restored!.OrderNumber);
        Assert.Equal([kept.Id, removed.Id], (await Table("2053-03")).Select(x => x.Id));
    }

    [Fact]
    public async Task Rollover_AppendsAnOrderThatReturnsToTheTableLaterInTheMonth()
    {
        factory.Clock.Set(2053, 4, 5);
        var a = await Create("2053-04", "2053-05-10");
        var b = await Create("2053-04", "2053-05-11");
        await Edit(a.Id, x => Pay(x, new DateTime(2053, 4, 28, 10, 0, 0, DateTimeKind.Utc)));
        factory.Clock.Set(2053, 5, 1);
        Assert.Equal([b.Id], (await Table("2053-05")).Select(x => x.Id));

        await Edit(a.Id, x => Pay(x, null));
        var may = await Table("2053-05");

        Assert.Equal([b.Id, a.Id], may.Select(x => x.Id));
        Assert.Equal([1, 2], may.Select(x => x.OrderNumber));
    }

    [Fact]
    public async Task Rollover_KeepsTheEarlierMonthsNumbersForThatMonthsTable()
    {
        factory.Clock.Set(2054, 1, 20);
        var a = await Create("2054-01", "2054-02-20");
        var b = await Create("2054-01", "2054-02-10");
        var c = await Create("2054-01", "2054-02-15");
        var january = (await Table("2054-01")).Select(x => (x.Id, x.OrderNumber)).ToList();
        Assert.Equal([(a.Id, 1), (b.Id, 2), (c.Id, 3)], january);

        factory.Clock.Set(2054, 2, 2);
        var february = (await Table("2054-02")).Select(x => (x.Id, x.OrderNumber)).ToList();

        Assert.Equal([(b.Id, 1), (c.Id, 2), (a.Id, 3)], february);
        Assert.Equal(january, (await Table("2054-01")).Select(x => (x.Id, x.OrderNumber)).ToList());
    }

    [Fact]
    public async Task Rollover_RemembersEveryMonthsNumberAcrossSeveralRollovers()
    {
        factory.Clock.Set(2054, 3, 5);
        var a = await Create("2054-03", "2054-05-20");
        var b = await Create("2054-03", "2054-04-10");
        factory.Clock.Set(2054, 4, 1);
        Assert.Equal([(b.Id, 1), (a.Id, 2)], (await Table("2054-04")).Select(x => (x.Id, x.OrderNumber)));
        var late = await Create("2054-04", "2054-04-02");
        await Edit(b.Id, x => x.Deadline = new DateOnly(2054, 6, 1));

        factory.Clock.Set(2054, 5, 1);
        var may = (await Table("2054-05")).Select(x => (x.Id, x.OrderNumber)).ToList();

        Assert.Equal([(late.Id, 1), (a.Id, 2), (b.Id, 3)], may);
        Assert.Equal([(a.Id, 1), (b.Id, 2)], (await Table("2054-03")).Where(x => x.ProductionMonth == "2054-03").Select(x => (x.Id, x.OrderNumber)).OrderBy(x => x.Item2));
        Assert.Equal([(b.Id, 1), (a.Id, 2), (late.Id, 3)], (await Table("2054-04")).Select(x => (x.Id, x.OrderNumber)));
    }

    [Fact]
    public async Task OrdersPaidOrShippedBeforeTheMonthAreNotCarriedAndKeepTheirNumber()
    {
        factory.Clock.Set(2054, 7, 10);
        var open = await Create("2054-07", "2054-07-30");
        var ready = await Create("2054-07", "2054-07-31");
        var paid = await Create("2054-07", "2054-07-05");
        var shipped = await Create("2054-07", "2054-07-06");
        await Edit(ready.Id, x => x.ReadyToShipAt = new DateTime(2054, 7, 20, 10, 0, 0, DateTimeKind.Utc));
        await Edit(paid.Id, x =>
        {
            x.ReadyToShipAt = new DateTime(2054, 7, 20, 10, 0, 0, DateTimeKind.Utc);
            x.PaidAt = new DateTime(2054, 7, 21, 10, 0, 0, DateTimeKind.Utc);
        });
        await Edit(shipped.Id, x => Pay(x, new DateTime(2054, 7, 22, 10, 0, 0, DateTimeKind.Utc)));

        factory.Clock.Set(2054, 8, 3);
        var august = await Table("2054-08");

        Assert.Equal([open.Id, ready.Id], august.Select(x => x.Id));
        Assert.Equal([1, 2], august.Select(x => x.OrderNumber));
        var july = (await Table("2054-07")).ToDictionary(x => x.Id, x => x.OrderNumber);
        Assert.Equal(1, july[open.Id]);
        Assert.Equal(2, july[ready.Id]);
        Assert.Equal(3, july[paid.Id]);
        Assert.Equal(4, july[shipped.Id]);
    }

    [Fact]
    public async Task OrdersPaidInsideTheMonthStayVisibleInIt()
    {
        factory.Clock.Set(2054, 9, 10);
        var order = await Create("2054-09", "2054-09-30");
        factory.Clock.Set(2054, 10, 2);
        Assert.Equal([order.Id], (await Table("2054-10")).Select(x => x.Id));

        await Edit(order.Id, x => Pay(x, new DateTime(2054, 10, 15, 10, 0, 0, DateTimeKind.Utc)));

        Assert.Equal([order.Id], (await Table("2054-10")).Select(x => x.Id));
        factory.Clock.Set(2054, 11, 2);
        Assert.Empty(await Table("2054-11"));
    }

    [Fact]
    public async Task FutureMonth_ReturnsAPolishValidationError()
    {
        factory.Clock.Set(2053, 6, 15);

        var response = await client.GetAsync("/api/orders?month=2053-07");

        await OrdersTestSupport.AssertValidationError(response, "month");
        Assert.Contains("przyszłego miesiąca", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/orders?month=2053-06")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/orders?month=2053-05")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/orders")).StatusCode);
    }
}
