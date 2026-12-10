using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class OnboardingAndQrSessionTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public OnboardingAndQrSessionTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Onboarding_TableQrLifecycle_PublicResolve_And_Revocation_WorkEndToEnd()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var client = _factory.CreateClient();

        // 1. Onboard Tenant A
        var registerReq = new RegisterTenantRequest(
            $"Bistro {suffix}",
            $"bistro-{suffix}",
            $"Bistro Kitchen {suffix}",
            "Main Floor",
            "MAIN",
            "UTC",
            "INR",
            "Owner One",
            $"owner-{suffix}@bistro.local",
            "OwnerPass123");

        using var regResp = await client.PostAsJsonAsync("/api/v1/onboarding/register", registerReq);
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var ownerAuth = await regResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(ownerAuth);
        var tenantId = ownerAuth.User.TenantId!.Value;

        // Duplicate slug returns 409 Conflict
        using var dupResp = await client.PostAsJsonAsync(
            "/api/v1/onboarding/register",
            registerReq with { OwnerEmail = $"other-{suffix}@bistro.local" });
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // 2. Fetch branches and update restaurant settings
        using var branchesReq = AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantId}/branches", ownerAuth.AccessToken);
        using var branchesResp = await client.SendAsync(branchesReq);
        Assert.Equal(HttpStatusCode.OK, branchesResp.StatusCode);
        var branches = await branchesResp.Content.ReadFromJsonAsync<List<BranchSummaryDto>>();
        Assert.NotNull(branches);
        var branch = Assert.Single(branches);

        using var settingsReq = AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/restaurants/{branch.RestaurantId}/settings",
            ownerAuth.AccessToken,
            new UpdateRestaurantSettingsRequest("USD", 8.25m, 2.00m, true, 120));
        using var settingsResp = await client.SendAsync(settingsReq);
        Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);

        // 3. Create dining area and table
        using var areaReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/areas",
            ownerAuth.AccessToken,
            new CreateDiningAreaRequest("Patio", 1));
        using var areaResp = await client.SendAsync(areaReq);
        Assert.Equal(HttpStatusCode.Created, areaResp.StatusCode);
        var area = await areaResp.Content.ReadFromJsonAsync<DiningAreaDto>();
        Assert.NotNull(area);

        using var tableReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables",
            ownerAuth.AccessToken,
            new CreateTableRequest("T-10", 4, area.Id));
        using var tableResp = await client.SendAsync(tableReq);
        Assert.Equal(HttpStatusCode.Created, tableResp.StatusCode);
        var table = await tableResp.Content.ReadFromJsonAsync<RestaurantTableDto>();
        Assert.NotNull(table);

        // Duplicate table number in same branch returns 409 Conflict
        using var dupTableReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables",
            ownerAuth.AccessToken,
            new CreateTableRequest("t-10", 2, area.Id));
        using var dupTableResp = await client.SendAsync(dupTableReq);
        Assert.Equal(HttpStatusCode.Conflict, dupTableResp.StatusCode);

        // 4. Generate QR token + verify SVG + verify raw token is hashed (never stored raw in DB)
        using var qrReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table.Id}/qr-tokens",
            ownerAuth.AccessToken,
            new GenerateQrTokenRequest(ExpiresInDays: 30, RevokeExisting: true));
        using var qrResp = await client.SendAsync(qrReq);
        Assert.Equal(HttpStatusCode.Created, qrResp.StatusCode);
        var generatedQr = await qrResp.Content.ReadFromJsonAsync<GeneratedQrTokenDto>();
        Assert.NotNull(generatedQr);
        Assert.Contains("<svg", generatedQr.SvgMarkup, StringComparison.OrdinalIgnoreCase);
        Assert.True(generatedQr.RawToken.Length >= 32);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.QrCodeTokens.AsNoTracking().SingleAsync(q => q.Id == generatedQr.Token.Id);
            Assert.NotEqual(generatedQr.RawToken, stored.TokenHash);
            Assert.Equal(64, stored.TokenHash.Length);
        }

        // 5. Public QR resolve -> creates session, returns minimal public metadata
        using var resolveResp = await client.PostAsJsonAsync(
            "/api/v1/public/qr/resolve",
            new ResolveQrRequest(generatedQr.ScanUrl));
        Assert.Equal(HttpStatusCode.OK, resolveResp.StatusCode);
        var resolved = await resolveResp.Content.ReadFromJsonAsync<QrResolveResponseDto>();
        Assert.NotNull(resolved);
        Assert.Equal("T-10", resolved.TableNumber);
        Assert.Equal("USD", resolved.CurrencyCode);
        Assert.Equal(8.25m, resolved.TaxRatePercent);

        // 6. Re-resolving with existingSessionToken resumes the same session
        using var resumeResp = await client.PostAsJsonAsync(
            "/api/v1/public/qr/resolve",
            new ResolveQrRequest(generatedQr.RawToken, resolved.SessionToken));
        Assert.Equal(HttpStatusCode.OK, resumeResp.StatusCode);
        var resumed = await resumeResp.Content.ReadFromJsonAsync<QrResolveResponseDto>();
        Assert.NotNull(resumed);
        Assert.Equal(resolved.SessionToken, resumed.SessionToken);

        // 7. Current session works while QR is active
        using (var currentReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/public/sessions/current"))
        {
            currentReq.Headers.Add("X-Guest-Session-Token", resolved.SessionToken);
            using var currentResp = await client.SendAsync(currentReq);
            Assert.Equal(HttpStatusCode.OK, currentResp.StatusCode);
        }

        // 8. Cross-tenant admin cannot revoke Tenant A's QR token
        using var otherRegResp = await client.PostAsJsonAsync(
            "/api/v1/onboarding/register",
            new RegisterTenantRequest(
                $"Other {suffix}",
                $"other-{suffix}",
                $"Other Rest {suffix}",
                "Main",
                "MAIN",
                "UTC",
                "INR",
                "Other Owner",
                $"other-owner-{suffix}@other.local",
                "OwnerPass123"));
        Assert.Equal(HttpStatusCode.Created, otherRegResp.StatusCode);
        var otherAuth = await otherRegResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(otherAuth);

        using (var crossReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table.Id}/qr-tokens/{generatedQr.Token.Id}/revoke",
            otherAuth.AccessToken))
        using (var crossResp = await client.SendAsync(crossReq))
        {
            Assert.Equal(HttpStatusCode.Forbidden, crossResp.StatusCode);
        }

        // 9. Owner revokes QR token -> public resolve AND active session immediately return 401
        using (var revokeReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table.Id}/qr-tokens/{generatedQr.Token.Id}/revoke",
            ownerAuth.AccessToken))
        using (var revokeResp = await client.SendAsync(revokeReq))
        {
            Assert.Equal(HttpStatusCode.NoContent, revokeResp.StatusCode);
        }

        using var revokedResolveResp = await client.PostAsJsonAsync(
            "/api/v1/public/qr/resolve",
            new ResolveQrRequest(generatedQr.RawToken));
        Assert.Equal(HttpStatusCode.Unauthorized, revokedResolveResp.StatusCode);

        using (var staleSessionReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/public/sessions/current"))
        {
            staleSessionReq.Headers.Add("X-Guest-Session-Token", resolved.SessionToken);
            using var staleSessionResp = await client.SendAsync(staleSessionReq);
            Assert.Equal(HttpStatusCode.Unauthorized, staleSessionResp.StatusCode);
        }

        // 10. Rotate-export SVG returns valid image/svg+xml and activates a fresh token
        using var exportReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table.Id}/qr-tokens/export-svg",
            ownerAuth.AccessToken);
        using var exportResp = await client.SendAsync(exportReq);
        Assert.Equal(HttpStatusCode.OK, exportResp.StatusCode);
        Assert.Equal("image/svg+xml", exportResp.Content.Headers.ContentType?.MediaType);
        var svgBody = await exportResp.Content.ReadAsStringAsync();
        Assert.Contains("<svg", svgBody, StringComparison.OrdinalIgnoreCase);
    }

    private static HttpRequestMessage AuthRequest(
        HttpMethod method,
        string uri,
        string accessToken,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }
}
