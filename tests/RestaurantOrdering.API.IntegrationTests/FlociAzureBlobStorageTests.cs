using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Infrastructure.Storage;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class FlociAzureBlobStorageTests : IClassFixture<ApiWebApplicationFactory>
{
    private const string DefaultFlociBlobConnectionString =
        "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;BlobEndpoint=http://127.0.0.1:4577/devstoreaccount1;QueueEndpoint=http://127.0.0.1:4577/devstoreaccount1-queue;TableEndpoint=http://127.0.0.1:4577/devstoreaccount1-table;";

    // Minimal valid 1x1 PNG bytes
    private static readonly byte[] TinyPngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    private readonly ApiWebApplicationFactory _factory;

    public FlociAzureBlobStorageTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void AzureBlobImageStorageService_RequiresConnectionString()
    {
        var options = Options.Create(new ImageStorageOptions
        {
            Provider = "AzureBlob",
            AzureBlob = new AzureBlobStorageOptions { ConnectionString = "" }
        });

        var ex = Assert.Throws<InvalidOperationException>(() =>
            new AzureBlobImageStorageService(options, NullLogger<AzureBlobImageStorageService>.Instance));

        Assert.Contains("ImageStorage:AzureBlob:ConnectionString", ex.Message);
    }

    [Fact]
    public async Task AzureBlobProvider_IsRejectedOnStartup_WhenConnectionStringMissing()
    {
        using var invalidFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ImageStorage:Provider", "AzureBlob");
            builder.UseSetting("ImageStorage:AzureBlob:ConnectionString", "");
        });

        // Resolving IImageStorageService triggers AzureBlobImageStorageService constructor validation.
        Assert.Throws<InvalidOperationException>(() =>
            invalidFactory.Services.GetRequiredService<Application.Common.Interfaces.IImageStorageService>());

        await Task.CompletedTask;
    }

    [Fact]
    public async Task AzureBlobImageStorage_WithFlociAz_UploadsDownloadsAndReplacesBlobs()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        var configuredConnStr = Environment.GetEnvironmentVariable("ImageStorage__AzureBlob__ConnectionString");
        var flociAvailable = !string.IsNullOrWhiteSpace(configuredConnStr) || await IsLocalFlociHealthyAsync();
        if (!flociAvailable)
        {
            return;
        }

        var connectionString = string.IsNullOrWhiteSpace(configuredConnStr)
            ? DefaultFlociBlobConnectionString
            : configuredConnStr;
        var containerName = Environment.GetEnvironmentVariable("ImageStorage__AzureBlob__ContainerName")
            ?? "restaurant-images-ci";

        using var flociFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ImageStorage:Provider", "AzureBlob");
            builder.UseSetting("ImageStorage:AzureBlob:ConnectionString", connectionString);
            builder.UseSetting("ImageStorage:AzureBlob:ContainerName", containerName);
            builder.UseSetting("ImageStorage:AzureBlob:CreateContainerIfNotExists", "true");
        });

        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var apiClient = flociFactory.CreateClient();

        using var regResp = await apiClient.PostAsJsonAsync(
            "/api/v1/onboarding/register",
            new RegisterTenantRequest(
                $"Floci Tenant {suffix}",
                $"floci-{suffix}",
                $"Floci Rest {suffix}",
                "Main",
                "MAIN",
                "UTC",
                "INR",
                "Floci Owner",
                $"floci-{suffix}@test.local",
                "OwnerPass123"));
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var auth = (await regResp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        var tenantId = auth.User.TenantId!.Value;

        var branches = await (await apiClient.SendAsync(
            AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantId}/branches", auth.AccessToken)))
            .Content.ReadFromJsonAsync<List<BranchSummaryDto>>();
        var restaurantId = branches![0].RestaurantId;

        var category = await (await apiClient.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/categories",
            auth.AccessToken,
            new CreateMenuCategoryRequest("Cloud Grill"))))
            .Content.ReadFromJsonAsync<MenuCategoryDto>();

        var item = await (await apiClient.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items",
            auth.AccessToken,
            new CreateMenuItemRequest(category!.Id, "Emulator Burger", 220.00m))))
            .Content.ReadFromJsonAsync<MenuItemDetailDto>();

        // 1. Upload menu item image to floci-az
        using var imgContent = BuildPngMultipart("dish.png");
        using var uploadReq = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items/{item!.Id}/image")
        {
            Content = imgContent
        };
        uploadReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        using var uploadResp = await apiClient.SendAsync(uploadReq);
        Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
        var updatedItem = (await uploadResp.Content.ReadFromJsonAsync<MenuItemDetailDto>())!;
        Assert.False(string.IsNullOrWhiteSpace(updatedItem.ImageUrl));
        Assert.StartsWith("http://", updatedItem.ImageUrl!, StringComparison.OrdinalIgnoreCase);

        using var externalHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        using var blobDownload = await externalHttp.GetAsync(updatedItem.ImageUrl);
        Assert.Equal(HttpStatusCode.OK, blobDownload.StatusCode);
        Assert.Equal("image/png", blobDownload.Content.Headers.ContentType?.MediaType);
        var downloadedBytes = await blobDownload.Content.ReadAsByteArrayAsync();
        Assert.Equal(TinyPngBytes, downloadedBytes);

        // 2. Upload branding logo, then replace it and verify old blob is removed
        using var logoContent1 = BuildPngMultipart("logo1.png");
        using var logoReq1 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tenants/{tenantId}/branding/logo")
        {
            Content = logoContent1
        };
        logoReq1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var logo1 = (await (await apiClient.SendAsync(logoReq1)).Content.ReadFromJsonAsync<TenantBrandingDto>())!;
        Assert.False(string.IsNullOrWhiteSpace(logo1.LogoUrl));

        using var logoContent2 = BuildPngMultipart("logo2.png");
        using var logoReq2 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tenants/{tenantId}/branding/logo")
        {
            Content = logoContent2
        };
        logoReq2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var logo2 = (await (await apiClient.SendAsync(logoReq2)).Content.ReadFromJsonAsync<TenantBrandingDto>())!;
        Assert.NotEqual(logo1.LogoUrl, logo2.LogoUrl);

        using var oldLogoResp = await externalHttp.GetAsync(logo1.LogoUrl);
        Assert.Equal(HttpStatusCode.NotFound, oldLogoResp.StatusCode);

        using var newLogoResp = await externalHttp.GetAsync(logo2.LogoUrl);
        Assert.Equal(HttpStatusCode.OK, newLogoResp.StatusCode);
    }

    private static MultipartFormDataContent BuildPngMultipart(string fileName)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(TinyPngBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private static HttpRequestMessage AuthRequest(
        HttpMethod method,
        string uri,
        string token,
        object? payload = null)
    {
        var req = new HttpRequestMessage(method, uri);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (payload is not null)
        {
            req.Content = JsonContent.Create(payload);
        }
        return req;
    }

    private static async Task<bool> IsLocalFlociHealthyAsync()
    {
        try
        {
            using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
            using var resp = await probe.GetAsync("http://127.0.0.1:4577/_floci/health");
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}
