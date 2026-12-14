using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace Backend.Tests;

public class AppInfoEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<JsonElement> GetInfo(string hostEnvironment, params (string Key, string Value)[] settings)
    {
        using var configured = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(hostEnvironment);
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });
        using var client = configured.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/app-info"));
        return document.RootElement.Clone();
    }

    private static string? Read(JsonElement info, string name) => info.GetProperty(name).GetString();

    [Theory]
    [InlineData("Development", "Local")]
    [InlineData("Production", "Production")]
    public async Task WithoutConfiguration_ReturnsDefaults(string hostEnvironment, string expected)
    {
        var info = await GetInfo(hostEnvironment);

        Assert.Equal(["environment", "version", "commitSha"], info.EnumerateObject().Select(property => property.Name));
        Assert.Equal(expected, Read(info, "environment"));
        Assert.Equal("dev", Read(info, "version"));
        Assert.Equal("local", Read(info, "commitSha"));
    }

    [Theory]
    [InlineData("Staging", "Staging")]
    [InlineData("staging", "Staging")]
    [InlineData("LOCAL", "Local")]
    [InlineData("Production", "Production")]
    [InlineData("something-else", "Production")]
    [InlineData("  ", "Local")]
    public async Task ConfiguredEnvironment_OverridesHostEnvironment(string configured, string expected)
    {
        var info = await GetInfo("Development", ("App:Environment", configured));

        Assert.Equal(expected, Read(info, "environment"));
    }

    [Fact]
    public async Task BuildMetadata_IsReturnedFromConfiguration()
    {
        var info = await GetInfo("Production", ("App:Version", "v1.2.3"), ("App:CommitSha", "a1b2c3d"));

        Assert.Equal("v1.2.3", Read(info, "version"));
        Assert.Equal("a1b2c3d", Read(info, "commitSha"));
    }
}

public class AppInfoEasyAuthTests(EasyAuthApiFactory factory) : IClassFixture<EasyAuthApiFactory>
{
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("eyJhdXRoX3R5cCI6ImFhZCJ9", HttpStatusCode.OK)]
    public async Task AppInfo_RequiresEasyAuthHeader(string? principal, HttpStatusCode expected)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/app-info");
        if (principal is not null)
        {
            request.Headers.TryAddWithoutValidation("X-MS-CLIENT-PRINCIPAL", principal);
        }

        using var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
    }
}
