using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using RestaurantOrdering.Application.Features.Auth;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class SecurityHardeningTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public SecurityHardeningTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SecurityHeaders_ArePresent_OnApiResponses()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/system/info");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.True(response.Headers.Contains("Permissions-Policy"));
    }

    [Fact]
    public async Task AuthEndpoint_EnforcesConfiguredRateLimit_And_ReturnsProblemDetails429()
    {
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:Enabled", "true");
            builder.UseSetting("RateLimiting:WindowSeconds", "60");
            builder.UseSetting("RateLimiting:AuthPermitLimit", "2");
        });

        using var client = limitedFactory.CreateClient();
        var badLogin = new LoginRequest("nobody@test.local", "WrongPass123");

        for (var i = 0; i < 2; i++)
        {
            using var resp = await client.PostAsJsonAsync("/api/v1/auth/login", badLogin);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, resp.StatusCode);
        }

        using var limitedResp = await client.PostAsJsonAsync("/api/v1/auth/login", badLogin);
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedResp.StatusCode);
        Assert.True(limitedResp.Headers.Contains("Retry-After"));

        var json = await limitedResp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("rate_limit_exceeded", doc.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task ProductionEnvironment_DisablesSwaggerByDefault()
    {
        using var prodFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Jwt:SigningKey", "prod-test-ephemeral-signing-key-32-chars");
            builder.UseSetting(
                "ConnectionStrings:DefaultConnection",
                "Host=127.0.0.1;Port=59999;Database=unused;Timeout=1");
        });

        using var client = prodFactory.CreateClient();
        using var swaggerResp = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.NotFound, swaggerResp.StatusCode);
    }
}
