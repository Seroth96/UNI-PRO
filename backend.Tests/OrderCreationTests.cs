using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;

namespace Backend.Tests;

public class OrderCreationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Theory]
    [InlineData("WP", 19, 7)]
    [InlineData("WPM", 19, 7)]
    [InlineData("WT", 0, 26)]
    [InlineData("USLUGA", 0, 26)]
    public async Task CreateOrder_GeneratesStagesAndCuttingPartsFromDictionaries(string fanTypeCode, int expectedTodo, int expectedNotApplicable)
    {
        var fanTypeId = await client.GetFanTypeId(fanTypeCode);

        var response = await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(fanTypeId, month: "2026-10"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = (await response.Content.ReadFromJsonAsync<OrderDto>(OrdersTestSupport.Json))!;
        Assert.Equal($"/api/orders/{order.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(fanTypeCode, order.FanTypeCode);
        Assert.Equal(8, order.Stages.Count);
        Assert.All(order.Stages, stage => Assert.Equal(ProductionTaskStatus.Todo, stage.Status));
        Assert.Equal(["W", "Pst", "Sp", "Mal/Śr", "Wy", "Sil", "M", "GOT"], order.Stages.Select(x => x.Code));
        Assert.Equal(26, order.CuttingParts.Count);
        Assert.Equal(expectedTodo, order.CuttingParts.Count(x => x.Status == ProductionTaskStatus.Todo));
        Assert.Equal(expectedNotApplicable, order.CuttingParts.Count(x => x.Status == ProductionTaskStatus.NotApplicable));
    }

    [Fact]
    public async Task CreateOrder_ForWp_MarksOnlyWpPartsAsTodo()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2026-09"));

        Assert.Equal(ProductionTaskStatus.Todo, order.CuttingParts.Single(x => x.Code == "S").Status);
        Assert.Equal(ProductionTaskStatus.NotApplicable, order.CuttingParts.Single(x => x.Code == "TW2").Status);
    }

    [Fact]
    public async Task CreateOrder_WithoutMaterial_UsesDefaultBlackSteel()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2026-06"));

        Assert.Equal("CZ", order.MaterialCode);
        Assert.Equal("Stal czarna", order.MaterialName);
        Assert.Equal(await client.GetMaterialId("CZ"), order.MaterialId);
    }

    [Theory]
    [InlineData("304", "Stal nierdzewna 304")]
    [InlineData("316", "Stal kwasoodporna 316")]
    public async Task CreateOrder_WithMaterial_StoresAndReturnsIt(string code, string name)
    {
        var materialId = await client.GetMaterialId(code);

        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2026-05", materialId: materialId));
        var fetched = await client.GetOrder(created.Id);

        Assert.Equal(code, fetched.MaterialCode);
        Assert.Equal(name, fetched.MaterialName);
        Assert.Equal(materialId, fetched.MaterialId);
    }

    [Fact]
    public async Task CreateOrder_RejectsUnknownMaterial()
    {
        var body = OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), materialId: 9999);

        await OrdersTestSupport.AssertValidationError(await client.PostAsJsonAsync("/api/orders", body), "materialId");
    }

    [Fact]
    public async Task CreateOrder_AssignsNextOrderNumberWithinMonth()
    {
        var fanTypeId = await client.GetFanTypeId("WP");

        var first = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2027-01"));
        var second = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2027-01"));
        var explicitNumber = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2027-01", orderNumber: 10));
        var afterExplicit = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2027-01"));
        var zeroNumber = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2027-01", orderNumber: 0));
        var otherMonth = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2027-02"));

        Assert.Equal(1, first.OrderNumber);
        Assert.Equal(2, second.OrderNumber);
        Assert.Equal(10, explicitNumber.OrderNumber);
        Assert.Equal(11, afterExplicit.OrderNumber);
        Assert.Equal(12, zeroNumber.OrderNumber);
        Assert.Equal(1, otherMonth.OrderNumber);
    }

    [Fact]
    public async Task CreateOrder_TrimsTextAndStoresOptionalFields()
    {
        var fanTypeId = await client.GetFanTypeId("WPM");

        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(
            fanTypeId, month: "2026-08", model: "  WPM280/420  ", company: " PIECO ", isUrgent: true, motorNote: " D ", notes: "   "));

        Assert.Equal("WPM280/420", order.ModelOrService);
        Assert.Equal("PIECO", order.Company);
        Assert.True(order.IsUrgent);
        Assert.Equal("D", order.MotorNote);
        Assert.Null(order.Notes);
        Assert.False(order.IsArchived);
        Assert.Equal(new DateOnly(2026, 12, 15), order.Deadline);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task CreateOrder_RejectsQuantityBelowOne(int quantity)
    {
        var body = OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), quantity: quantity);

        await OrdersTestSupport.AssertValidationError(await client.PostAsJsonAsync("/api/orders", body), "quantity");
    }

    [Fact]
    public async Task CreateOrder_RejectsUnknownFanType()
    {
        var response = await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(fanTypeId: 9999));

        await OrdersTestSupport.AssertValidationError(response, "fanTypeId");
    }

    [Theory]
    [InlineData("2026-13")]
    [InlineData("2026-00")]
    [InlineData("2026/11")]
    [InlineData("26-11")]
    [InlineData("")]
    public async Task CreateOrder_RejectsInvalidProductionMonth(string month)
    {
        var body = OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: month);

        await OrdersTestSupport.AssertValidationError(await client.PostAsJsonAsync("/api/orders", body), "productionMonth");
    }

    [Fact]
    public async Task CreateOrder_RejectsMissingRequiredFields()
    {
        var fanTypeId = await client.GetFanTypeId("WP");

        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(fanTypeId, company: " ")), "company");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(fanTypeId, model: "")), "modelOrService");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/orders", new { fanTypeId, modelOrService = "WP", company = "X", quantity = 1, productionMonth = "2026-11" }), "deadline");
    }

    [Fact]
    public async Task GetOrder_ReturnsCreatedOrderAndNotFoundForUnknownId()
    {
        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2026-07"));

        var fetched = await client.GetOrder(created.Id);
        var missing = await client.GetAsync("/api/orders/999999");

        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal(26, fetched.CuttingParts.Count);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
