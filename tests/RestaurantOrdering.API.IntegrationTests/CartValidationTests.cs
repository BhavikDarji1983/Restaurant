using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class CartValidationTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public CartValidationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ValidateCart_RecalculatesServerPricesTaxesAndEnforcesAvailabilityAndModifierRules()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var client = _factory.CreateClient();

        // 1. Onboard restaurant with 5% tax and 10% service charge
        using var regResp = await client.PostAsJsonAsync(
            "/api/v1/onboarding/register",
            new RegisterTenantRequest(
                $"Cart Tenant {suffix}",
                $"cart-{suffix}",
                $"Cart Rest {suffix}",
                "Main",
                "MAIN",
                "UTC",
                "INR",
                "Owner Cart",
                $"cart-owner-{suffix}@test.local",
                "OwnerPass123"));
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var ownerAuth = (await regResp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        var tenantId = ownerAuth.User.TenantId!.Value;

        using var branchReq = AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantId}/branches", ownerAuth.AccessToken);
        using var branchResp = await client.SendAsync(branchReq);
        var branch = (await branchResp.Content.ReadFromJsonAsync<List<BranchSummaryDto>>())![0];
        var restaurantId = branch.RestaurantId;

        using var settingsReq = AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/settings",
            ownerAuth.AccessToken,
            new UpdateRestaurantSettingsRequest("INR", 5.00m, 10.00m, true, 180));
        await client.SendAsync(settingsReq);

        // 2. Create category, item with variant + required modifier group + 2 modifiers, and a sold-out item
        using var catResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/categories",
            ownerAuth.AccessToken,
            new CreateMenuCategoryRequest("Bowls")));
        var category = (await catResp.Content.ReadFromJsonAsync<MenuCategoryDto>())!;

        using var itemResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items",
            ownerAuth.AccessToken,
            new CreateMenuItemRequest(category.Id, "Ramen Bowl", 200.00m)));
        var ramen = (await itemResp.Content.ReadFromJsonAsync<MenuItemDetailDto>())!;

        using var variantResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items/{ramen.Id}/variants",
            ownerAuth.AccessToken,
            new CreateMenuItemVariantRequest("Large", 250.00m)));
        var largeVariant = (await variantResp.Content.ReadFromJsonAsync<MenuItemVariantDto>())!;

        using var groupResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items/{ramen.Id}/modifier-groups",
            ownerAuth.AccessToken,
            new CreateModifierGroupRequest("Broth", IsRequired: true, MinSelections: 1, MaxSelections: 1)));
        var brothGroup = (await groupResp.Content.ReadFromJsonAsync<MenuItemModifierGroupDto>())!;

        using var mod1Resp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/modifier-groups/{brothGroup.Id}/modifiers",
            ownerAuth.AccessToken,
            new CreateModifierRequest("Spicy Miso", 30.00m)));
        var spicyMiso = (await mod1Resp.Content.ReadFromJsonAsync<MenuItemModifierDto>())!;

        using var mod2Resp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/modifier-groups/{brothGroup.Id}/modifiers",
            ownerAuth.AccessToken,
            new CreateModifierRequest("Shoyu", 0.00m)));
        var shoyu = (await mod2Resp.Content.ReadFromJsonAsync<MenuItemModifierDto>())!;

        using var soldOutItemResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items",
            ownerAuth.AccessToken,
            new CreateMenuItemRequest(category.Id, "Matcha Cake", 150.00m)));
        var cake = (await soldOutItemResp.Content.ReadFromJsonAsync<MenuItemDetailDto>())!;

        // Cap ramen stock at 3, mark cake unavailable
        await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/menu/items/{ramen.Id}/availability",
            ownerAuth.AccessToken,
            new UpdateBranchMenuItemAvailabilityRequest(true, 3, null, null)));

        await client.SendAsync(AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/menu/items/{cake.Id}/availability",
            ownerAuth.AccessToken,
            new UpdateBranchMenuItemAvailabilityRequest(false, 0, null, "Out of stock")));

        // 3. Create table + QR + guest session
        using var tableResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables",
            ownerAuth.AccessToken,
            new CreateTableRequest("T-01", 4)));
        var table = (await tableResp.Content.ReadFromJsonAsync<RestaurantTableDto>())!;

        using var qrResp = await client.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table.Id}/qr-tokens",
            ownerAuth.AccessToken,
            new GenerateQrTokenRequest()));
        var qr = (await qrResp.Content.ReadFromJsonAsync<GeneratedQrTokenDto>())!;

        using var resolveResp = await client.PostAsJsonAsync(
            "/api/v1/public/qr/resolve",
            new ResolveQrRequest(qr.RawToken));
        var session = (await resolveResp.Content.ReadFromJsonAsync<QrResolveResponseDto>())!;

        // 4. Valid cart -> server calculates (250 + 30) * 2 = 560 subtotal, 56 service, 28 tax, 644 total
        using (var validCartReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/public/cart/validate"))
        {
            validCartReq.Headers.Add("X-Guest-Session-Token", session.SessionToken);
            validCartReq.Content = JsonContent.Create(new ValidateCartRequest(
            [
                new CartLineRequest(ramen.Id, largeVariant.Id, [spicyMiso.Id], 2, "Extra hot")
            ]));
            using var resp = await client.SendAsync(validCartReq);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var validated = (await resp.Content.ReadFromJsonAsync<ValidatedCartResponseDto>())!;
            Assert.True(validated.IsValid);
            Assert.Empty(validated.Issues);
            Assert.Equal(560.00m, validated.Subtotal);
            Assert.Equal(56.00m, validated.ServiceChargeAmount);
            Assert.Equal(28.00m, validated.TaxAmount);
            Assert.Equal(644.00m, validated.TotalAmount);
        }

        // 5. Invalid cart: missing required modifier + exceeding max selections + stock exceeded + sold-out item
        using (var invalidCartReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/public/cart/validate"))
        {
            invalidCartReq.Headers.Add("X-Guest-Session-Token", session.SessionToken);
            invalidCartReq.Content = JsonContent.Create(new ValidateCartRequest(
            [
                new CartLineRequest(ramen.Id, largeVariant.Id, [spicyMiso.Id, shoyu.Id], 4),
                new CartLineRequest(cake.Id, null, [], 1)
            ]));
            using var resp = await client.SendAsync(invalidCartReq);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var validated = (await resp.Content.ReadFromJsonAsync<ValidatedCartResponseDto>())!;
            Assert.False(validated.IsValid);
            Assert.Contains(validated.Issues, i => i.Code == "insufficient_stock");
            Assert.Contains(validated.Issues, i => i.Code == "modifier_max_exceeded");
            Assert.Contains(validated.Issues, i => i.Code == "item_sold_out");
        }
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
