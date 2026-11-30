using System.Net;
using System.Net.Http.Json;
using Backend.Data;

namespace Backend.Tests;

public class OrderQueryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task GetOrders_FiltersByMonthAndSortsByOrderNumber()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-01", orderNumber: 5));
        await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-01", orderNumber: 2));
        await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-02"));

        var orders = await client.GetOrders("?month=2028-01");

        Assert.Equal([2, 5], orders.Select(x => x.OrderNumber));
        Assert.All(orders, order => Assert.Equal("2028-01", order.ProductionMonth));
        Assert.All(orders, order => Assert.Equal(8, order.Stages.Count));
    }

    [Fact]
    public async Task GetOrders_FiltersByFanTypeCodeIgnoringCase()
    {
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2028-03"));
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WPM"), month: "2028-03"));
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("USLUGA"), month: "2028-03"));

        var wpm = await client.GetOrders("?month=2028-03&fanTypeCode=WPM");
        var lowerCase = await client.GetOrders("?month=2028-03&fanTypeCode=wpm");
        var unknown = await client.GetOrders("?month=2028-03&fanTypeCode=XYZ");

        Assert.Equal("WPM", Assert.Single(wpm).FanTypeCode);
        Assert.Equal(wpm.Select(x => x.Id), lowerCase.Select(x => x.Id));
        Assert.Empty(unknown);
    }

    [Fact]
    public async Task GetOrders_FiltersByCompanyAndSearchIgnoringCase()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-04", model: "Model A", company: "Łódź Fan"));
        await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-04", model: "Model B", company: "PIECO", motorNote: "GAL", notes: "Pilne dla klienta"));

        Assert.Equal("Łódź Fan", Assert.Single(await client.GetOrders("?month=2028-04&company=łódź")).Company);
        Assert.Equal("PIECO", Assert.Single(await client.GetOrders("?month=2028-04&search=gal")).Company);
        Assert.Equal("PIECO", Assert.Single(await client.GetOrders("?month=2028-04&search=PILNE")).Company);
        Assert.Equal("Model A", Assert.Single(await client.GetOrders("?month=2028-04&search=model%20a")).ModelOrService);
        Assert.Equal("PIECO", Assert.Single(await client.GetOrders("?month=2028-04&search=pieco")).Company);
        Assert.Empty(await client.GetOrders("?month=2028-04&search=brak"));
    }

    [Fact]
    public async Task GetOrders_HidesDoneOrdersWhenGotStageIsDone()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        var finished = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-05"));
        var open = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-05"));
        var gotStageId = finished.Stages.Single(x => x.Code == "GOT").StageId;

        var patch = await client.SetStageStatus(finished.Id, gotStageId, "Done");

        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal(2, (await client.GetOrders("?month=2028-05")).Count);
        Assert.Equal(open.Id, Assert.Single(await client.GetOrders("?month=2028-05&hideDone=true")).Id);
        Assert.Equal(2, (await client.GetOrders("?month=2028-05&hideDone=false")).Count);
    }

    [Fact]
    public async Task GetOrders_HideDoneKeepsOrdersWithGotInProgress()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2028-07"));
        await client.SetStageStatus(order.Id, order.Stages.Single(x => x.Code == "GOT").StageId, "InProgress");

        Assert.Single(await client.GetOrders("?month=2028-07&hideDone=true"));
    }

    [Fact]
    public async Task GetOrders_ExcludesArchivedUnlessRequested()
    {
        var fanTypeId = await client.GetFanTypeId("WP");
        await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-06"));
        var toArchive = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2028-06"));

        var archive = await client.PutAsJsonAsync($"/api/orders/{toArchive.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2028-06", isArchived: true));

        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        Assert.Single(await client.GetOrders("?month=2028-06"));
        var all = await client.GetOrders("?month=2028-06&includeArchived=true");
        Assert.Equal(2, all.Count);
        Assert.Contains(all, x => x.IsArchived && x.Id == toArchive.Id);
    }

    [Fact]
    public async Task GetOrders_RejectsMalformedMonthFilter()
    {
        await OrdersTestSupport.AssertValidationError(await client.GetAsync("/api/orders?month=2026-13"), "month");
    }
}
