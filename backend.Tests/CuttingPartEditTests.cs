using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Dictionaries;

namespace Backend.Tests;

public class CuttingPartEditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Create_ReturnsCreatedWithTrimmedFields()
    {
        var response = await client.PostAsJsonAsync(
            "/api/dictionaries/cutting-parts",
            new { code = " NP1 ", name = " Nowa część ", isCnc = true, displayOrder = 91, columnGroup = " " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await DictionaryEditSupport.Read<CuttingPartDto>(response);
        Assert.Equal(new CuttingPartDto(created.Id, "NP1", "Nowa część", true, 91, null), created);
        Assert.Equal($"/api/dictionaries/cutting-parts/{created.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Create_AddsNotApplicableRecordsToExistingOrdersSoTheyCanBeEdited()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2035-02"));

        var partId = await client.CreatePart("NP2");
        var refreshed = await client.GetOrder(order.Id);
        var patch = await client.SetPartStatus(order.Id, partId, "InProgress");

        var added = Assert.Single(refreshed.CuttingParts, x => x.CuttingPartId == partId);
        Assert.Equal(ProductionTaskStatus.NotApplicable, added.Status);
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal(ProductionTaskStatus.InProgress, (await client.GetOrder(order.Id)).CuttingParts.Single(x => x.CuttingPartId == partId).Status);
    }

    [Fact]
    public async Task Create_MakesNewOrdersIncludeThePartAsNotApplicableUntilAssigned()
    {
        var partId = await client.CreatePart("NP3");

        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2035-03"));

        Assert.Equal((await client.GetParts()).Count, order.CuttingParts.Count);
        Assert.Equal(ProductionTaskStatus.NotApplicable, order.CuttingParts.Single(x => x.CuttingPartId == partId).Status);
    }

    [Theory]
    [InlineData("ł")]
    [InlineData("Ł")]
    public async Task Create_RejectsDuplicateCodeIgnoringCase(string code)
    {
        var response = await client.PostAsJsonAsync("/api/dictionaries/cutting-parts", new { code, name = "Duplikat", isCnc = true, displayOrder = 1 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(code, await DictionaryEditSupport.Detail(response), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_ValidatesFields()
    {
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/cutting-parts", new { code = "", name = "N", isCnc = true, displayOrder = 1 }), "code");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/cutting-parts", new { code = "X", name = " ", isCnc = true, displayOrder = 1 }), "name");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/cutting-parts", new { code = "X", name = "N", isCnc = true, displayOrder = -5 }), "displayOrder");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/cutting-parts", new { code = "X", name = "N", isCnc = true, displayOrder = 1, columnGroup = new string('G', 40) }), "columnGroup");
    }

    [Fact]
    public async Task Update_ChangesFieldsAndRejectsClashingCode()
    {
        var id = await client.CreatePart("UP1", "Stara", true, 92);

        var ok = await client.PutAsJsonAsync($"/api/dictionaries/cutting-parts/{id}", new { code = "UP1B", name = "Nowa", isCnc = false, displayOrder = 93, columnGroup = "G-1" });
        var clash = await client.PutAsJsonAsync($"/api/dictionaries/cutting-parts/{id}", new { code = "TW", name = "Nowa", isCnc = false, displayOrder = 93 });
        var missing = await client.PutAsJsonAsync("/api/dictionaries/cutting-parts/99999", new { code = "ZZ", name = "N", isCnc = true, displayOrder = 1 });

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(new CuttingPartDto(id, "UP1B", "Nowa", false, 93, "G-1"), await DictionaryEditSupport.Read<CuttingPartDto>(ok));
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesPartThatIsOnlyNotApplicableEverywhere()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2035-04"));
        var partId = await client.CreatePart("DP1");

        var response = await client.DeleteAsync($"/api/dictionaries/cutting-parts/{partId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(await client.GetParts(), x => x.Id == partId);
        Assert.DoesNotContain((await client.GetOrder(order.Id)).CuttingParts, x => x.CuttingPartId == partId);
    }

    [Fact]
    public async Task Delete_IsBlockedWhenAnyOrderHasThePartInAnotherStatusThanNotApplicable()
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2035-05"));
        var partId = await client.CreatePart("DP2");
        await client.SetPartStatus(order.Id, partId, "Done");

        var response = await client.DeleteAsync($"/api/dictionaries/cutting-parts/{partId}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("DP2", await DictionaryEditSupport.Detail(response));
        Assert.Contains(await client.GetParts(), x => x.Id == partId);
    }

    [Fact]
    public async Task Delete_IsBlockedForSeededPartUsedByOrders()
    {
        await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2035-06"));
        var id = await client.GetPartId("Ł");

        var response = await client.DeleteAsync($"/api/dictionaries/cutting-parts/{id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ReturnsNotFoundForUnknownId()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/dictionaries/cutting-parts/99999")).StatusCode);
    }
}
