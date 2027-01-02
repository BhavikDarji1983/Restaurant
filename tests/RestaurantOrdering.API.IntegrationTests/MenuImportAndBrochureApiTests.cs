using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class MenuImportAndBrochureApiTests : IClassFixture<ApiWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ApiWebApplicationFactory _factory;

    public MenuImportAndBrochureApiTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ImportPreviewConfirm_BrochurePublish_And_QrDisplayModeSwitch_WorkEndToEnd()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        using var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];

        using var regResp = await client.PostAsJsonAsync(
            "/api/v1/onboarding/register",
            new RegisterTenantRequest(
                $"Brochure Org {suffix}",
                $"brochure-{suffix}",
                $"Brochure Rest {suffix}",
                "Main",
                "MAIN",
                "UTC",
                "INR",
                "Owner User",
                $"owner-brochure-{suffix}@test.local",
                "OwnerPass123"));
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var auth = (await regResp.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions))!;
        var tenantId = auth.User.TenantId!.Value;

        var branches = await (await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantId}/branches",
            auth.AccessToken))).Content.ReadFromJsonAsync<List<BranchSummaryDto>>(JsonOptions);
        var branch = branches![0];
        var restaurantId = branch.RestaurantId;

        // 1. Preview CSV import
        var csv = "Category,Item Name,Price,Description,Vegetarian\nStarters,Garlic Bread,149.00,Toasted with herbs,yes\n";
        using var previewReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/import/preview",
            auth.AccessToken);
        using var form = new MultipartFormDataContent();
        var fileBytes = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        fileBytes.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileBytes, "file", "menu.csv");
        previewReq.Content = form;

        using var previewResp = await client.SendAsync(previewReq);
        Assert.Equal(HttpStatusCode.OK, previewResp.StatusCode);
        var preview = (await previewResp.Content.ReadFromJsonAsync<MenuImportPreviewResponseDto>(JsonOptions))!;
        Assert.Single(preview.Rows);
        Assert.Equal("Garlic Bread", preview.Rows[0].ItemName);

        // 2. Confirm import (first creates category + item; second skips duplicate)
        var confirmPayload = new ConfirmMenuImportRequest(
            [new ConfirmMenuImportItemRequest("Starters", "Garlic Bread", 149.00m, "Toasted with herbs", IsVegetarian: true)],
            "skip",
            AutoCreateCategories: true);

        var firstConfirm = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/import/confirm",
            auth.AccessToken,
            confirmPayload))).Content.ReadFromJsonAsync<ConfirmMenuImportResultDto>(JsonOptions);
        Assert.Equal(1, firstConfirm!.CategoriesCreated);
        Assert.Equal(1, firstConfirm.ItemsCreated);

        var secondConfirm = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/import/confirm",
            auth.AccessToken,
            confirmPayload))).Content.ReadFromJsonAsync<ConfirmMenuImportResultDto>(JsonOptions);
        Assert.Equal(0, secondConfirm!.ItemsCreated);
        Assert.Equal(1, secondConfirm.ItemsSkipped);

        // 3. Create table QR and verify default mode is DigitalMenu
        var table = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables",
            auth.AccessToken,
            new CreateTableRequest("T-1", 4)))).Content.ReadFromJsonAsync<RestaurantTableDto>(JsonOptions);

        var qr = await (await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table!.Id}/qr-tokens",
            auth.AccessToken,
            new GenerateQrTokenRequest()))).Content.ReadFromJsonAsync<GeneratedQrTokenDto>(JsonOptions);

        var resolved = await (await client.PostAsJsonAsync(
            "/api/v1/public/qr/resolve",
            new ResolveQrRequest(qr!.RawToken))).Content.ReadFromJsonAsync<QrResolveResponseDto>(JsonOptions);
        Assert.Equal("DigitalMenu", resolved!.QrDisplayMode);

        // 4. Save & publish brochure, switch QR mode to Brochure, confirm same QR immediately returns Brochure!
        var brochureDraft = await (await client.SendAsync(AuthRequest(
            HttpMethod.Get,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/brochure",
            auth.AccessToken))).Content.ReadFromJsonAsync<MenuBrochureDto>(JsonOptions);
        Assert.Single(brochureDraft!.Sections);

        using var publishResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/brochure/publish",
            auth.AccessToken));
        Assert.Equal(HttpStatusCode.OK, publishResp.StatusCode);

        using var switchResp = await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/qr-display-mode",
            auth.AccessToken,
            new UpdateQrDisplayModeRequest("Brochure")));
        Assert.Equal(HttpStatusCode.OK, switchResp.StatusCode);

        using var publicMenuReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/public/menu");
        publicMenuReq.Headers.Add("X-Guest-Session-Token", resolved.SessionToken);
        var publicMenu = await (await client.SendAsync(publicMenuReq))
            .Content.ReadFromJsonAsync<PublicMenuResponseDto>(JsonOptions);

        Assert.Equal("Brochure", publicMenu!.QrDisplayMode);
        Assert.NotNull(publicMenu.Brochure);
        Assert.Single(publicMenu.Brochure!.Sections);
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
}
