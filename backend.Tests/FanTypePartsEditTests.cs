using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Dictionaries;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class FanTypePartsEditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    private async Task<HttpResponseMessage> Assign(int fanTypeId, params int[] partIds) =>
        await client.PutAsJsonAsync($"/api/dictionaries/fan-types/{fanTypeId}/parts", new { cuttingPartIds = partIds });

    private async Task<List<string>> AssignedCodes(string fanTypeCode) =>
        (await client.GetFromJsonAsync<List<CuttingPartDto>>($"/api/dictionaries/cutting-parts?fanTypeCode={fanTypeCode}"))!.Select(x => x.Code).ToList();

    [Fact]
    public async Task Replace_StoresDefaultAssignmentsForANewFanType()
    {
        var typeId = await client.CreateFanType("PA1");
        var ids = new[] { await client.GetPartId("Ł"), await client.GetPartId("TW") };

        var response = await Assign(typeId, ids);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var links = await DictionaryEditSupport.Read<List<FanTypePartDto>>(response);
        Assert.Equal(["Ł", "TW"], links.Select(x => x.CuttingPartCode));
        Assert.All(links, link => Assert.True(link.IsDefault));
        Assert.Equal(["Ł", "TW"], await AssignedCodes("PA1"));
    }

    [Fact]
    public async Task Replace_RemovesPreviousAssignmentsIgnoresDuplicatesAndAllowsEmptyList()
    {
        var typeId = await client.CreateFanType("PA2");
        var lopatki = await client.GetPartId("Ł");
        var tarcza = await client.GetPartId("TW");
        var tn = await client.GetPartId("TN");
        await Assign(typeId, lopatki, tarcza);

        await Assign(typeId, tn, tn, tarcza);
        var afterReplace = await AssignedCodes("PA2");
        await Assign(typeId);

        Assert.Equal(["TW", "TN"], afterReplace);
        Assert.Empty(await AssignedCodes("PA2"));
    }

    [Fact]
    public async Task Replace_NeverDeletesLinkRows_AndKeepsAssignmentsOfRemovedParts()
    {
        var typeId = await client.CreateFanType("SD1");
        var partId = await client.CreatePart("SD1P");
        var lopatki = await client.GetPartId("Ł");
        await Assign(typeId, partId, lopatki);

        await client.DeleteAsync($"/api/dictionaries/cutting-parts/{partId}");
        await Assign(typeId);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var links = await db.FanTypeParts.Where(x => x.FanTypeId == typeId).ToListAsync();
        Assert.Equal(2, links.Count);
        Assert.True(links.Single(x => x.CuttingPartId == partId).IsDefault);
        Assert.False(links.Single(x => x.CuttingPartId == lopatki).IsDefault);
        Assert.Empty(await AssignedCodes("SD1"));
        Assert.Equal(HttpStatusCode.OK, (await Assign(typeId, lopatki)).StatusCode);
        Assert.Equal(["Ł"], await AssignedCodes("SD1"));
    }

    [Fact]
    public async Task Replace_RejectsRemovedParts()
    {
        var typeId = await client.CreateFanType("SD2");
        var partId = await client.CreatePart("SD2P");
        await client.DeleteAsync($"/api/dictionaries/cutting-parts/{partId}");

        await OrdersTestSupport.AssertValidationError(await Assign(typeId, partId), "cuttingPartIds");
    }

    [Fact]
    public async Task Replace_RejectsRemovedFanType()
    {
        var typeId = await client.CreateFanType("SD3");
        await client.DeleteAsync($"/api/dictionaries/fan-types/{typeId}");

        Assert.Equal(HttpStatusCode.NotFound, (await Assign(typeId)).StatusCode);
    }

    [Fact]
    public async Task Replace_RejectsUnknownPartsAndMissingList_AndReturnsNotFoundForUnknownType()
    {
        var typeId = await client.CreateFanType("PA3");

        await OrdersTestSupport.AssertValidationError(await Assign(typeId, 99999), "cuttingPartIds");
        await OrdersTestSupport.AssertValidationError(
            await client.PutAsJsonAsync($"/api/dictionaries/fan-types/{typeId}/parts", new { cuttingPartIds = (int[]?)null }), "cuttingPartIds");
        Assert.Equal(HttpStatusCode.NotFound, (await Assign(99999)).StatusCode);
    }

    [Fact]
    public async Task NewOrders_GetAssignedPartsAsTodoAndTheRestAsNotApplicable()
    {
        var typeId = await client.CreateFanType("PA4");
        var lopatki = await client.GetPartId("Ł");
        var tn = await client.GetPartId("TN");
        await Assign(typeId, lopatki, tn);

        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(typeId, month: "2036-01"));

        Assert.Equal(["Ł", "TN"], order.CuttingParts.Where(x => x.Status == ProductionTaskStatus.Todo).Select(x => x.Code));
        Assert.All(order.CuttingParts.Where(x => x.CuttingPartId != lopatki && x.CuttingPartId != tn), part => Assert.Equal(ProductionTaskStatus.NotApplicable, part.Status));
    }

    [Fact]
    public async Task ChangingAssignments_DoesNotChangeExistingOrders()
    {
        var typeId = await client.CreateFanType("PA5");
        var lopatki = await client.GetPartId("Ł");
        var before = await client.CreateOrder(OrdersTestSupport.OrderBody(typeId, month: "2036-02"));

        await Assign(typeId, lopatki);
        var existing = await client.GetOrder(before.Id);
        var after = await client.CreateOrder(OrdersTestSupport.OrderBody(typeId, month: "2036-02"));

        Assert.All(existing.CuttingParts, part => Assert.Equal(ProductionTaskStatus.NotApplicable, part.Status));
        Assert.Equal(ProductionTaskStatus.Todo, after.CuttingParts.Single(x => x.CuttingPartId == lopatki).Status);
    }

    [Fact]
    public async Task TransportFan_CanBeGivenPartsFromTheDictionaryLikeOtherTypes()
    {
        var wt = await client.GetFanTypeId("WT");
        Assert.Empty(await AssignedCodes("WT"));
        var ids = new[] { await client.GetPartId("Ł"), await client.GetPartId("TW"), await client.GetPartId("TN") };

        var response = await Assign(wt, ids);
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(wt, month: "2036-03"));
        var dictionaries = await client.GetFromJsonAsync<DictionariesDto>("/api/dictionaries");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["Ł", "TW", "TN"], await AssignedCodes("WT"));
        Assert.Equal(["Ł", "TW", "TN"], order.CuttingParts.Where(x => x.Status == ProductionTaskStatus.Todo).Select(x => x.Code));
        Assert.Equal(3, order.CuttingParts.Count(x => x.Status == ProductionTaskStatus.Todo));
        Assert.Equal(order.CuttingParts.Count - 3, order.CuttingParts.Count(x => x.Status == ProductionTaskStatus.NotApplicable));
        Assert.Equal(3, dictionaries!.FanTypeParts.Count(x => x.FanTypeCode == "WT"));
    }
}
