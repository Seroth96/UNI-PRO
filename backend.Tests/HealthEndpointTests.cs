using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Backend.Tests;

public class HealthEndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task GetHealth_ReturnsOkWithReachableInMemoryDatabase()
    {
        using var client = CreateClient("Data Source=:memory:");

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.Equal(new HealthResponse("ok", true), body);
    }

    [Fact]
    public async Task GetHealth_ReportsReachableDatabaseWhenFileDoesNotExistYet()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var file = Path.Combine(directory, "nested", "unipro.db");

        try
        {
            using var client = CreateClient($"Data Source={file}");

            var response = await client.GetAsync("/api/health");

            var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
            Assert.Equal(new HealthResponse("ok", true), body);
            Assert.True(File.Exists(file));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, recursive: true);
        }
    }

    private HttpClient CreateClient(string connectionString) => factory
        .WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:Default", connectionString))
        .CreateClient();
}
