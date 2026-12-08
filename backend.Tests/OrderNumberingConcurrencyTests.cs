using System.Net;
using System.Net.Http.Json;
using Backend.Orders;

namespace Backend.Tests;

public sealed class OrderNumberingConcurrencyTests : IDisposable
{
    private const int Parallel = 20;

    private readonly ApiFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task Orders_added_at_the_same_time_get_consecutive_numbers()
    {
        var client = factory.CreateClientAt(2026, 11, 10);
        var fanTypeId = await client.GetFanTypeId("WP");

        await InParallel(Parallel, _ => client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId)));

        await AssertNumbered(client, "2026-11", Parallel);
    }

    [Fact]
    public async Task Restored_and_added_orders_do_not_share_numbers()
    {
        var client = factory.CreateClientAt(2099, 3, 10);
        var fanTypeId = await client.GetFanTypeId("WP");
        var body = OrdersTestSupport.OrderBody(fanTypeId, month: "2099-03");
        List<int> removed = [];
        for (var i = 0; i < Parallel / 2; i++)
        {
            var order = await client.CreateOrder(body);
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/orders/{order.Id}")).StatusCode);
            removed.Add(order.Id);
        }

        await InParallel(Parallel, async i =>
        {
            if (i % 2 == 0)
            {
                Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/orders/{removed[i / 2]}/restore", null)).StatusCode);
            }
            else
            {
                await client.CreateOrder(body);
            }
        });

        await AssertNumbered(client, "2099-03", Parallel);
    }

    [Fact]
    public async Task Orders_moved_to_a_month_at_the_same_time_get_consecutive_numbers()
    {
        var client = factory.CreateClientAt(2026, 11, 10);
        var fanTypeId = await client.GetFanTypeId("WP");
        List<int> ids = [];
        for (var i = 0; i < Parallel; i++)
        {
            ids.Add((await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2026-10"))).Id);
        }

        await InParallel(Parallel, async i =>
        {
            var response = await client.PutAsJsonAsync($"/api/orders/{ids[i]}", OrdersTestSupport.OrderBody(fanTypeId));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        });

        await AssertNumbered(client, "2026-11", Parallel);
    }

    [Fact]
    public async Task First_requests_of_a_new_month_roll_over_once()
    {
        var client = factory.CreateClientAt(2026, 11, 10);
        var fanTypeId = await client.GetFanTypeId("WP");
        for (var i = 0; i < Parallel / 2; i++)
        {
            await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId));
        }

        factory.Clock.Set(2026, 12, 1);
        await InParallel(Parallel, async i =>
        {
            if (i % 2 == 0)
            {
                await client.GetOrders("?month=2026-12&includeCarryOver=true");
            }
            else
            {
                await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2026-12"));
            }
        });

        await AssertNumbered(client, "2026-12", Parallel);
        var previous = await client.GetOrders("?month=2026-11");
        Assert.Equal(Enumerable.Range(1, Parallel / 2), previous.Select(x => x.OrderNumber));
    }

    private static Task InParallel(int count, Func<int, Task> action) =>
        Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(() => action(i))));

    private static async Task AssertNumbered(HttpClient client, string month, int count)
    {
        var orders = await client.GetOrders($"?month={month}&includeCarryOver=true");
        Assert.Equal(Enumerable.Range(1, count), orders.Select(x => x.OrderNumber).Order());
    }
}
