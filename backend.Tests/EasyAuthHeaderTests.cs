using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace Backend.Tests;

public class EasyAuthApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Auth:RequireEasyAuthHeader", "true");
    }
}

public class EasyAuthHeaderTests(EasyAuthApiFactory factory) : IClassFixture<EasyAuthApiFactory>
{
    private async Task<HttpStatusCode> Send(string method, string path, string? principal = null)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (principal is not null)
        {
            request.Headers.TryAddWithoutValidation("X-MS-CLIENT-PRINCIPAL", principal);
        }

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    [Theory]
    [InlineData("GET", "/api/dictionaries")]
    [InlineData("GET", "/API/Dictionaries")]
    [InlineData("GET", "/api/orders?month=2026-12")]
    [InlineData("POST", "/api/orders")]
    [InlineData("PUT", "/api/orders/1")]
    [InlineData("DELETE", "/api/orders/1")]
    [InlineData("GET", "/api")]
    [InlineData("GET", "/api/does-not-exist")]
    [InlineData("GET", "/api/healthz")]
    [InlineData("GET", "/api/health/details")]
    public async Task ApiRequestWithoutHeader_ReturnsUnauthorized(string method, string path) =>
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(method, path));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ApiRequestWithBlankHeader_ReturnsUnauthorized(string principal) =>
        Assert.Equal(HttpStatusCode.Unauthorized, await Send("GET", "/api/dictionaries", principal));

    [Theory]
    [InlineData("/api/dictionaries", HttpStatusCode.OK)]
    [InlineData("/api/does-not-exist", HttpStatusCode.NotFound)]
    public async Task ApiRequestWithHeader_IsHandled(string path, HttpStatusCode expected) =>
        Assert.Equal(expected, await Send("GET", path, "eyJhdXRoX3R5cCI6ImFhZCJ9"));

    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/health/")]
    [InlineData("/API/Health")]
    public async Task HealthWithoutHeader_ReturnsOk(string path) =>
        Assert.Equal(HttpStatusCode.OK, await Send("GET", path));

    [Fact]
    public async Task PathOutsideApiWithoutHeader_IsNotBlocked() =>
        Assert.NotEqual(HttpStatusCode.Unauthorized, await Send("GET", "/apix"));
}

public class EasyAuthHeaderDisabledTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task ApiRequestWithoutHeader_IsHandledByDefault()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/dictionaries");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
