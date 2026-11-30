using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Backend.Tests;

public class HealthEndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient client = factory
        .WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:Default", "Data Source=:memory:"))
        .CreateClient();

    [Fact]
    public async Task GetHealth_ReturnsOkWithReachableDatabase()
    {
        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.Equal(new HealthResponse("ok", true), body);
    }
}
