using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Dictionaries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class FanTypeEditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Create_NormalizesCodeToUpperCaseAndReturnsCreated()
    {
        var response = await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code = " tst ", name = " Nowy typ ", displayOrder = 9 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await DictionaryEditSupport.Read<FanTypeDto>(response);
        Assert.Equal("TST", created.Code);
        Assert.Equal("Nowy typ", created.Name);
        Assert.Equal($"/api/dictionaries/fan-types/{created.Id}", response.Headers.Location?.OriginalString);
        Assert.Contains(await client.GetFanTypes(), x => x.Id == created.Id);
    }

    [Theory]
    [InlineData("wp")]
    [InlineData("WP")]
    public async Task Create_RejectsDuplicateCodeIgnoringCase(string code)
    {
        var response = await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code, name = "Duplikat", displayOrder = 1 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("WP", await DictionaryEditSupport.Detail(response));
    }

    [Fact]
    public async Task Create_ValidatesRequiredFieldsLengthsAndOrder()
    {
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code = " ", name = "", displayOrder = -1 }), "code");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code = "X", name = "", displayOrder = 1 }), "name");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code = "X", name = "N", displayOrder = -1 }), "displayOrder");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code = new string('A', 33), name = "N", displayOrder = 1 }), "code");
    }

    [Fact]
    public async Task Update_ChangesFields()
    {
        var id = await client.CreateFanType("UPD", "Stara nazwa", 20);

        var response = await client.PutAsJsonAsync($"/api/dictionaries/fan-types/{id}", new { code = "upd2", name = "Nowa nazwa", displayOrder = 30 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await DictionaryEditSupport.Read<FanTypeDto>(response);
        Assert.Equal(new FanTypeDto(id, "UPD2", "Nowa nazwa", 30), updated);
    }

    [Fact]
    public async Task Update_AllowsKeepingTheSameCodeButRejectsAnotherTypesCode()
    {
        var id = await client.CreateFanType("UPD3");

        var same = await client.PutAsJsonAsync($"/api/dictionaries/fan-types/{id}", new { code = "UPD3", name = "Zmieniona", displayOrder = 1 });
        var clash = await client.PutAsJsonAsync($"/api/dictionaries/fan-types/{id}", new { code = "WPM", name = "Zmieniona", displayOrder = 1 });

        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
    }

    [Fact]
    public async Task Update_ReturnsNotFoundForUnknownIdAndValidationErrorForInvalidBody()
    {
        var id = await client.CreateFanType("UPD4");

        var missing = await client.PutAsJsonAsync("/api/dictionaries/fan-types/99999", new { code = "ABC", name = "N", displayOrder = 1 });
        var invalid = await client.PutAsJsonAsync($"/api/dictionaries/fan-types/{id}", new { code = "", name = "N", displayOrder = 1 });

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await OrdersTestSupport.AssertValidationError(invalid, "code");
    }

    [Fact]
    public async Task Delete_SoftDeletesTypeAndKeepsItsAssignmentsInTheDatabase()
    {
        var typeId = await client.CreateFanType("DEL1");
        var partId = await client.GetPartId("Ł");
        await client.PutAsJsonAsync($"/api/dictionaries/fan-types/{typeId}/parts", new { cuttingPartIds = new[] { partId } });

        var response = await client.DeleteAsync($"/api/dictionaries/fan-types/{typeId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(await client.GetFanTypes(), x => x.Id == typeId);
        Assert.Empty(await client.GetFromJsonAsync<List<CuttingPartDto>>("/api/dictionaries/cutting-parts?fanTypeCode=DEL1") ?? []);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.NotNull((await db.FanTypes.SingleAsync(x => x.Id == typeId)).RemovedAt);
        Assert.True(await db.FanTypeParts.AnyAsync(x => x.FanTypeId == typeId && x.CuttingPartId == partId));
    }

    [Fact]
    public async Task Delete_IsAllowedWhenOrdersUseTheTypeAndTheyKeepItMarkedAsRemoved()
    {
        var typeId = await client.CreateFanType("DEL2");
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(typeId, month: "2035-01"));

        var response = await client.DeleteAsync($"/api/dictionaries/fan-types/{typeId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(await client.GetFanTypes(), x => x.Id == typeId);
        var reloaded = await client.GetOrder(order.Id);
        Assert.Equal("DEL2", reloaded.FanTypeCode);
        Assert.True(reloaded.FanTypeRemoved);
    }

    [Fact]
    public async Task RemovedType_CannotBeChosenForNewOrdersButExistingOrdersMayKeepIt()
    {
        var typeId = await client.CreateFanType("DEL3");
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(typeId, month: "2035-02"));
        await client.DeleteAsync($"/api/dictionaries/fan-types/{typeId}");

        var created = await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(typeId, month: "2035-02"));
        var kept = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(typeId, month: "2035-02", company: "Zmieniona"));
        var moved = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2035-02"));
        var back = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(typeId, month: "2035-02"));

        await OrdersTestSupport.AssertValidationError(created, "fanTypeId");
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        await OrdersTestSupport.AssertValidationError(back, "fanTypeId");
    }

    [Fact]
    public async Task Create_RejectsCodeOfARemovedTypeWithAHint()
    {
        var typeId = await client.CreateFanType("DEL4");
        await client.DeleteAsync($"/api/dictionaries/fan-types/{typeId}");

        var response = await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code = "del4", name = "Ponownie", displayOrder = 1 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("usunięty", await DictionaryEditSupport.Detail(response));
    }

    [Fact]
    public async Task Delete_ReturnsNotFoundForUnknownId()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/dictionaries/fan-types/99999")).StatusCode);
    }
}
