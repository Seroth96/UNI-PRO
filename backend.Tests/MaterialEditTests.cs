using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Dictionaries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class MaterialEditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Create_AddsNonDefaultMaterialAndKeepsTheDefault()
    {
        var response = await client.PostAsJsonAsync("/api/dictionaries/materials", new { code = " AL ", name = " Aluminium ", displayOrder = 4, isDefault = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await DictionaryEditSupport.Read<MaterialDto>(response);
        Assert.Equal(new MaterialDto(created.Id, "AL", "Aluminium", 4, false), created);
        Assert.Equal("CZ", Assert.Single(await client.GetMaterials(), x => x.IsDefault).Code);
    }

    [Theory]
    [InlineData("cz")]
    [InlineData("304")]
    public async Task Create_RejectsDuplicateCodeIgnoringCase(string code)
    {
        var response = await client.PostAsJsonAsync("/api/dictionaries/materials", new { code, name = "Duplikat", displayOrder = 1, isDefault = false });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(code, await DictionaryEditSupport.Detail(response), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_ValidatesFields()
    {
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/materials", new { code = "", name = "N", displayOrder = 1, isDefault = false }), "code");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/materials", new { code = "X", name = "", displayOrder = 1, isDefault = false }), "name");
        await OrdersTestSupport.AssertValidationError(
            await client.PostAsJsonAsync("/api/dictionaries/materials", new { code = "X", name = "N", displayOrder = -1, isDefault = false }), "displayOrder");
    }

    [Fact]
    public async Task Update_ChangesFields()
    {
        var id = await client.CreateMaterial("UPM1", "Stara");

        var response = await client.PutAsJsonAsync($"/api/dictionaries/materials/{id}", new { code = "UPM2", name = "Nowa", displayOrder = 7, isDefault = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new MaterialDto(id, "UPM2", "Nowa", 7, false), await DictionaryEditSupport.Read<MaterialDto>(response));
    }

    [Fact]
    public async Task Update_RejectsClashingCodeAndUnknownId()
    {
        var id = await client.CreateMaterial("UPM3");

        var clash = await client.PutAsJsonAsync($"/api/dictionaries/materials/{id}", new { code = "316", name = "N", displayOrder = 1, isDefault = false });
        var missing = await client.PutAsJsonAsync("/api/dictionaries/materials/99999", new { code = "ZZ", name = "N", displayOrder = 1, isDefault = false });

        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Update_CannotUnsetTheOnlyDefaultMaterial()
    {
        var current = (await client.GetMaterials()).Single(x => x.IsDefault);

        var response = await client.PutAsJsonAsync($"/api/dictionaries/materials/{current.Id}", new { code = current.Code, name = current.Name, displayOrder = current.DisplayOrder, isDefault = false });

        await OrdersTestSupport.AssertValidationError(response, "isDefault");
        Assert.Equal(current.Id, Assert.Single(await client.GetMaterials(), x => x.IsDefault).Id);
    }

    [Fact]
    public async Task Delete_SoftDeletesMaterial()
    {
        var id = await client.CreateMaterial("DELM1");

        var response = await client.DeleteAsync($"/api/dictionaries/materials/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(await client.GetMaterials(), x => x.Id == id);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.NotNull((await db.Materials.SingleAsync(x => x.Id == id)).RemovedAt);
    }

    [Fact]
    public async Task Delete_IsBlockedForDefaultMaterial()
    {
        var current = (await client.GetMaterials()).Single(x => x.IsDefault);

        var response = await client.DeleteAsync($"/api/dictionaries/materials/{current.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("domyślny", await DictionaryEditSupport.Detail(response));
    }

    [Fact]
    public async Task Delete_IsAllowedWhenOrdersUseTheMaterialAndTheyKeepItMarkedAsRemoved()
    {
        var id = await client.CreateMaterial("DELM2");
        var fanTypeId = await client.GetFanTypeId("WP");
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(fanTypeId, month: "2035-07", materialId: id));

        var response = await client.DeleteAsync($"/api/dictionaries/materials/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var reloaded = await client.GetOrder(order.Id);
        Assert.Equal("DELM2", reloaded.MaterialCode);
        Assert.True(reloaded.MaterialRemoved);

        var created = await client.PostAsJsonAsync("/api/orders", OrdersTestSupport.OrderBody(fanTypeId, month: "2035-07", materialId: id));
        await OrdersTestSupport.AssertValidationError(created, "materialId");
        var kept = await client.PutAsJsonAsync($"/api/orders/{order.Id}", OrdersTestSupport.OrderBody(fanTypeId, month: "2035-07", materialId: id));
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
    }

    [Fact]
    public async Task Create_RejectsCodeOfARemovedMaterialWithAHint()
    {
        var id = await client.CreateMaterial("DELM3");
        await client.DeleteAsync($"/api/dictionaries/materials/{id}");

        var response = await client.PostAsJsonAsync("/api/dictionaries/materials", new { code = "delm3", name = "Ponownie", displayOrder = 1, isDefault = false });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("usunięty", await DictionaryEditSupport.Detail(response));
    }

    [Fact]
    public async Task Delete_ReturnsNotFoundForUnknownId()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/dictionaries/materials/99999")).StatusCode);
    }
}

public class MaterialDefaultTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task SettingANewDefault_ClearsTheFlagOnTheOtherMaterialsAndNewOrdersUseIt()
    {
        var created = await client.PostAsJsonAsync("/api/dictionaries/materials", new { code = "DEF1", name = "Nowy domyślny", displayOrder = 9, isDefault = true });
        var id = (await DictionaryEditSupport.Read<MaterialDto>(created)).Id;

        var materials = await client.GetMaterials();
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2035-08"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(id, Assert.Single(materials, x => x.IsDefault).Id);
        Assert.Equal("DEF1", order.MaterialCode);
    }

    [Fact]
    public async Task UpdatingAMaterialToDefault_MovesTheDefaultFlag()
    {
        var first = await client.CreateMaterial("DEF2");
        var second = await client.CreateMaterial("DEF3");

        await client.PutAsJsonAsync($"/api/dictionaries/materials/{first}", new { code = "DEF2", name = "Domyślny", displayOrder = 1, isDefault = true });
        await client.PutAsJsonAsync($"/api/dictionaries/materials/{second}", new { code = "DEF3", name = "Domyślny", displayOrder = 1, isDefault = true });

        Assert.Equal(second, Assert.Single(await client.GetMaterials(), x => x.IsDefault).Id);
    }
}
