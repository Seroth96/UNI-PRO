using Backend.Orders;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class OrderListNumberTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    private async Task<OrderDto> Create(string month, string deadline, string company = "BECZ", string fanType = "WP") =>
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId(fanType), month: month, deadline: deadline, company: company));

    private async Task<List<OrderDto>> List(string query) => await client.GetOrders(query);

    [Fact]
    public async Task List_IsSortedByDeadlineAndNumberedInThatOrder()
    {
        var late = await Create("2044-01", "2044-01-30");
        var early = await Create("2044-01", "2044-01-05");
        var middle = await Create("2044-01", "2044-01-15");

        var orders = await List("?month=2044-01");

        Assert.Equal([early.Id, middle.Id, late.Id], orders.Select(x => x.Id));
        Assert.Equal([1, 2, 3], orders.Select(x => x.ListNumber));
    }

    [Fact]
    public async Task ListNumbers_DoNotDependOnTheStoredOrderNumberAndHaveNoGaps()
    {
        var first = await Create("2044-02", "2044-02-10");
        await Create("2044-02", "2044-02-11");
        var third = await Create("2044-02", "2044-02-12");
        await client.DeleteAsync($"/api/orders/{first.Id}");

        var orders = await List("?month=2044-02");

        Assert.Equal([1, 2], orders.Select(x => x.ListNumber));
        Assert.Contains(orders, x => x.Id == third.Id && x.OrderNumber != x.ListNumber);
    }

    [Fact]
    public async Task ListNumbers_StayTheSameWhenFiltersNarrowTheList()
    {
        var a = await Create("2044-03", "2044-03-01", "AAA", "WP");
        var b = await Create("2044-03", "2044-03-02", "BBB", "WPM");
        var c = await Create("2044-03", "2044-03-03", "CCC", "WP");

        var wp = await List("?month=2044-03&fanTypeCode=WP");
        var search = await List("?month=2044-03&search=BBB");
        var hideDone = await List("?month=2044-03&hideDone=true");

        Assert.Equal([(a.Id, 1), (c.Id, 3)], wp.Select(x => (x.Id, x.ListNumber!.Value)));
        Assert.Equal([(b.Id, 2)], search.Select(x => (x.Id, x.ListNumber!.Value)));
        Assert.Equal([1, 2, 3], hideDone.Select(x => x.ListNumber!.Value));
    }

    [Fact]
    public async Task CarriedOverOrder_GetsItsPositionFromTheDeadlineInTheNewMonth()
    {
        var carried = await Create("2044-04", "2044-05-04");
        var own1 = await Create("2044-05", "2044-05-02");
        var own2 = await Create("2044-05", "2044-05-20");

        var may = await List("?month=2044-05&includeCarryOver=true");
        var april = await List("?month=2044-04&includeCarryOver=true");

        var mine = may.Where(x => x.Id == own1.Id || x.Id == carried.Id || x.Id == own2.Id).Select(x => x.Id).ToList();
        Assert.Equal([own1.Id, carried.Id, own2.Id], mine);
        Assert.Equal(Enumerable.Range(1, may.Count), may.Select(x => x.ListNumber!.Value));
        Assert.Equal(Enumerable.Range(1, april.Count), april.Select(x => x.ListNumber!.Value));
        Assert.Contains(april, x => x.Id == carried.Id);
    }

    [Fact]
    public async Task ShippedOrdersLeaveTheNumberingOfLaterMonths()
    {
        var shipped = await Create("2044-06", "2044-06-01");
        var open = await Create("2044-06", "2044-06-02");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Backend.Data.AppDbContext>();
        var order = await db.Orders.FindAsync(shipped.Id);
        var shippedAt = new DateTime(2044, 6, 10, 12, 0, 0, DateTimeKind.Utc);
        order!.ReadyToShipAt = shippedAt;
        order.PaidAt = shippedAt;
        order.ShippedAt = shippedAt;
        await db.SaveChangesAsync();

        var july = await List("?month=2044-07&includeCarryOver=true");

        Assert.Contains(july, x => x.Id == open.Id);
        Assert.DoesNotContain(july, x => x.Id == shipped.Id);
        Assert.Equal(Enumerable.Range(1, july.Count), july.Select(x => x.ListNumber!.Value));
    }

    [Fact]
    public async Task WithoutMonth_NumbersAllOrdersByDeadline()
    {
        var first = await Create("2044-08", "2044-08-01");
        var second = await Create("2044-09", "2044-09-01");

        var all = await List("");

        var numbers = all.Select(x => x.ListNumber!.Value).ToList();
        Assert.Equal(Enumerable.Range(1, all.Count), numbers);
        Assert.True(all.FindIndex(x => x.Id == first.Id) < all.FindIndex(x => x.Id == second.Id));
    }

    [Fact]
    public async Task SingleOrderResponses_DoNotCarryAListNumber()
    {
        var order = await Create("2044-10", "2044-10-10");

        Assert.Null(order.ListNumber);
        Assert.Null((await client.GetOrder(order.Id)).ListNumber);
    }
}
