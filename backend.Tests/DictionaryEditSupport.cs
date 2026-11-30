using System.Net.Http.Json;
using System.Text.Json;
using Backend.Dictionaries;

namespace Backend.Tests;

internal static class DictionaryEditSupport
{
    public static async Task<List<CuttingPartDto>> GetParts(this HttpClient client) =>
        (await client.GetFromJsonAsync<List<CuttingPartDto>>("/api/dictionaries/cutting-parts"))!;

    public static async Task<int> GetPartId(this HttpClient client, string code) =>
        (await client.GetParts()).Single(x => x.Code == code).Id;

    public static async Task<List<MaterialDto>> GetMaterials(this HttpClient client) =>
        (await client.GetFromJsonAsync<List<MaterialDto>>("/api/dictionaries/materials"))!;

    public static async Task<List<FanTypeDto>> GetFanTypes(this HttpClient client) =>
        (await client.GetFromJsonAsync<List<FanTypeDto>>("/api/dictionaries/fan-types"))!;

    public static async Task<string> Detail(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("detail").GetString()!;
    }

    public static async Task<T> Read<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(OrdersTestSupport.Json))!;

    public static async Task<int> CreateFanType(this HttpClient client, string code, string name = "Typ testowy", int displayOrder = 50)
    {
        var response = await client.PostAsJsonAsync("/api/dictionaries/fan-types", new { code, name, displayOrder });
        response.EnsureSuccessStatusCode();
        return (await Read<FanTypeDto>(response)).Id;
    }

    public static async Task<int> CreatePart(this HttpClient client, string code, string name = "Część testowa", bool isCnc = true, int displayOrder = 90)
    {
        var response = await client.PostAsJsonAsync("/api/dictionaries/cutting-parts", new { code, name, isCnc, displayOrder, columnGroup = (string?)null });
        response.EnsureSuccessStatusCode();
        return (await Read<CuttingPartDto>(response)).Id;
    }

    public static async Task<int> CreateMaterial(this HttpClient client, string code, string name = "Materiał testowy", bool isDefault = false)
    {
        var response = await client.PostAsJsonAsync("/api/dictionaries/materials", new { code, name, displayOrder = 50, isDefault });
        response.EnsureSuccessStatusCode();
        return (await Read<MaterialDto>(response)).Id;
    }
}
