using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Backend.Dictionaries;
using Backend.Orders;

namespace Backend.Tests;

internal static class OrdersTestSupport
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static HttpClient CreateClientAt(this ApiFactory factory, int year, int month, int day)
    {
        factory.Clock.Set(year, month, day);
        return factory.CreateClient();
    }

    public static async Task<int> GetFanTypeId(this HttpClient client, string code)
    {
        var fanTypes = await client.GetFromJsonAsync<List<FanTypeDto>>("/api/dictionaries/fan-types");
        return fanTypes!.Single(x => x.Code == code).Id;
    }

    public static async Task<int> GetMaterialId(this HttpClient client, string code)
    {
        var materials = await client.GetFromJsonAsync<List<MaterialDto>>("/api/dictionaries/materials");
        return materials!.Single(x => x.Code == code).Id;
    }

    public static object OrderBody(
        int fanTypeId,
        string month = "2026-11",
        int? materialId = null,
        string model = "WP-DEMO-100",
        string company = "KLIENT-A",
        int quantity = 1,
        int? orderNumber = null,
        bool isUrgent = false,
        string? motorNote = null,
        string? notes = null,
        string deadline = "2026-12-15") =>
        new
        {
            orderNumber,
            modelOrService = model,
            fanTypeId,
            materialId,
            company,
            quantity,
            deadline,
            isUrgent,
            motorNote,
            notes,
            productionMonth = month,
        };

    public static async Task<OrderDto> CreateOrder(this HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/orders", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderDto>(Json))!;
    }

    public static async Task<OrderDto> GetOrder(this HttpClient client, int id) =>
        (await client.GetFromJsonAsync<OrderDto>($"/api/orders/{id}", Json))!;

    public static async Task<List<OrderDto>> GetOrders(this HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<List<OrderDto>>($"/api/orders{query}", Json))!;

    public static Task<HttpResponseMessage> SetStageStatus(this HttpClient client, int orderId, int stageId, object status) =>
        client.PatchAsJsonAsync($"/api/orders/{orderId}/stages/{stageId}", new { status });

    public static Task<HttpResponseMessage> SetPartStatus(this HttpClient client, int orderId, int cuttingPartId, object status) =>
        client.PatchAsJsonAsync($"/api/orders/{orderId}/cutting-parts/{cuttingPartId}", new { status });

    public static Task<HttpResponseMessage> SetUnitStageStatus(this HttpClient client, int orderId, int unitNumber, int stageId, object? status) =>
        client.PatchAsJsonAsync($"/api/orders/{orderId}/units/{unitNumber}/stages/{stageId}", new { status });

    public static Task<HttpResponseMessage> SetUnitPartStatus(this HttpClient client, int orderId, int unitNumber, int cuttingPartId, object? status) =>
        client.PatchAsJsonAsync($"/api/orders/{orderId}/units/{unitNumber}/cutting-parts/{cuttingPartId}", new { status });
    public static async Task AssertValidationError(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _), $"Brak błędu walidacji dla pola {field}");
    }
}
