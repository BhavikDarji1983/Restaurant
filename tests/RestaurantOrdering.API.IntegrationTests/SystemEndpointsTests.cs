using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using RestaurantOrdering.Application.Features.System;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    private const string ApiUserSecretsId = "3778f9a5-b026-4f82-95c3-1b06063d5098";

    public bool HasConfiguredPostgres { get; } = DetectConfiguredPostgres();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Seed:RunOnStartup", "false");

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Jwt__SigningKey")) &&
            !HasUserSecretsFile())
        {
            builder.UseSetting(
                "Jwt:SigningKey",
                "test-only-ephemeral-signing-key-32-chars-min");
        }

        if (!HasConfiguredPostgres)
        {
            builder.UseSetting(
                "ConnectionStrings:DefaultConnection",
                "Host=127.0.0.1;Port=59999;Database=restaurant_ordering_unavailable;Timeout=1;Command Timeout=1");
        }
    }

    private static bool DetectConfiguredPostgres()
    {
        return !string.IsNullOrWhiteSpace(
                   Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")) ||
               HasUserSecretsFile();
    }

    private static bool HasUserSecretsFile()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            return false;
        }

        var secretsPath = Path.Combine(appData, "Microsoft", "UserSecrets", ApiUserSecretsId, "secrets.json");
        return File.Exists(secretsPath);
    }
}

public sealed class SystemEndpointsTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public SystemEndpointsTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetSystemInfo_ReturnsOkAndCorrelationId()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/system/info");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("X-Correlation-ID", out var headers));
        Assert.False(string.IsNullOrWhiteSpace(headers.FirstOrDefault()));

        var dto = await response.Content.ReadFromJsonAsync<SystemInfoDto>();
        Assert.NotNull(dto);
        Assert.Equal("RestaurantOrdering.API", dto.Service);
        Assert.Equal("Development", dto.Environment);
    }

    [Fact]
    public async Task GetSystemInfo_EchoesValidIncomingCorrelationId()
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/info");
        request.Headers.Add("X-Correlation-ID", "trace-phase1-001");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("trace-phase1-001", response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task GetHealthLive_ReturnsOk()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Healthy", body);
    }

    [Fact]
    public async Task GetHealthReady_ReflectsPostgresAvailability()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/health/ready");
        var body = await response.Content.ReadAsStringAsync();

        if (_factory.HasConfiguredPostgres)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Healthy", body);
            Assert.Contains("postgresql", body);
        }
        else
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains("Unhealthy", body);
        }
    }

    [Fact]
    public async Task GetHealthReady_WhenDatabaseUnreachable_Returns503WithoutLeakingConnectionDetails()
    {
        using var unreachableFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Seed:RunOnStartup", "false");
            builder.UseSetting(
                "ConnectionStrings:DefaultConnection",
                "Host=127.0.0.1;Port=59999;Database=restaurant_ordering_unavailable;Password=secret_should_not_leak;Timeout=1;Command Timeout=1");
        });

        using var client = unreachableFactory.CreateClient();
        using var response = await client.GetAsync("/health/ready");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("Unhealthy", body);
        Assert.DoesNotContain("secret_should_not_leak", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("127.0.0.1", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetSwaggerJson_InDevelopment_ReturnsOk()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("RestaurantOrdering API", body);
    }
}
