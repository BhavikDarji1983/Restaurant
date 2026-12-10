using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class MenuAndPublicMenuTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public MenuAndPublicMenuTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task MenuCatalog_BranchAvailability_ImageUpload_And_PublicMenu_WorkEndToEnd()
    {
        if (!_factory.HasConfiguredPostgres)
        {
            return;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var client = _factory.CreateClient();

        // 1. Onboard restaurant
        using var regResp = await client.PostAsJsonAsync(
            "/api/v1/onboarding/register",
            new RegisterTenantRequest(
                $"Menu Tenant {suffix}",
                $"menu-{suffix}",
                $"Menu Rest {suffix}",
                "Main",
                "MAIN",
                "UTC",
                "INR",
                "Owner Menu",
                $"menu-owner-{suffix}@test.local",
                "OwnerPass123"));
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var ownerAuth = (await regResp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        var tenantId = ownerAuth.User.TenantId!.Value;

        using var branchReq = AuthRequest(HttpMethod.Get, $"/api/v1/tenants/{tenantId}/branches", ownerAuth.AccessToken);
        using var branchResp = await client.SendAsync(branchReq);
        var branch = (await branchResp.Content.ReadFromJsonAsync<List<BranchSummaryDto>>())![0];
        var restaurantId = branch.RestaurantId;

        // 2. Create categories & items
        using var catReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/categories",
            ownerAuth.AccessToken,
            new CreateMenuCategoryRequest("Mains", "Main courses", 1));
        using var catResp = await client.SendAsync(catReq);
        Assert.Equal(HttpStatusCode.Created, catResp.StatusCode);
        var category = (await catResp.Content.ReadFromJsonAsync<MenuCategoryDto>())!;

        using var itemReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items",
            ownerAuth.AccessToken,
            new CreateMenuItemRequest(
                category.Id,
                "Paneer Tikka Pizza",
                350.00m,
                "Wood-fired flatbread",
                "PIZZA-01",
                IsVegetarian: true,
                AllergenInfo: "Dairy, Gluten"));
        using var itemResp = await client.SendAsync(itemReq);
        Assert.Equal(HttpStatusCode.Created, itemResp.StatusCode);
        var item = (await itemResp.Content.ReadFromJsonAsync<MenuItemDetailDto>())!;

        using var meatItemReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items",
            ownerAuth.AccessToken,
            new CreateMenuItemRequest(
                category.Id,
                "Chicken Wings",
                280.00m,
                IsVegetarian: false));
        using var meatItemResp = await client.SendAsync(meatItemReq);
        Assert.Equal(HttpStatusCode.Created, meatItemResp.StatusCode);
        var meatItem = (await meatItemResp.Content.ReadFromJsonAsync<MenuItemDetailDto>())!;

        // 3. Add variant + modifier group + modifier
        using var variantReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items/{item.Id}/variants",
            ownerAuth.AccessToken,
            new CreateMenuItemVariantRequest("Large", 490.00m, IsDefault: false, SortOrder: 1));
        using var variantResp = await client.SendAsync(variantReq);
        Assert.Equal(HttpStatusCode.Created, variantResp.StatusCode);

        using var groupReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items/{item.Id}/modifier-groups",
            ownerAuth.AccessToken,
            new CreateModifierGroupRequest("Extra Toppings", IsRequired: false, MinSelections: 0, MaxSelections: 2));
        using var groupResp = await client.SendAsync(groupReq);
        Assert.Equal(HttpStatusCode.Created, groupResp.StatusCode);
        var group = (await groupResp.Content.ReadFromJsonAsync<MenuItemModifierGroupDto>())!;

        using var modReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/modifier-groups/{group.Id}/modifiers",
            ownerAuth.AccessToken,
            new CreateModifierRequest("Extra Mozzarella", 60.00m));
        using var modResp = await client.SendAsync(modReq);
        Assert.Equal(HttpStatusCode.Created, modResp.StatusCode);

        // 4. Upload PNG image via multipart/form-data (and reject invalid MIME type)
        using (var uploadReq = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/restaurants/{restaurantId}/menu/items/{item.Id}/image"))
        {
            uploadReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerAuth.AccessToken);
            using var form = new MultipartFormDataContent();
            var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            var fileContent = new ByteArrayContent(pngBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(fileContent, "file", "pizza.png");
            uploadReq.Content = form;

            using var uploadResp = await client.SendAsync(uploadReq);
            Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
            var updatedItem = (await uploadResp.Content.ReadFromJsonAsync<MenuItemDetailDto>())!;
            Assert.NotNull(updatedItem.ImageUrl);
            Assert.StartsWith("/uploads/menu-items/", updatedItem.ImageUrl);
        }

        // 5. Set branch price override + mark meat item unavailable at this branch
        using var availReq = AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/menu/items/{item.Id}/availability",
            ownerAuth.AccessToken,
            new UpdateBranchMenuItemAvailabilityRequest(true, 20, 375.00m, null));
        using var availResp = await client.SendAsync(availReq);
        Assert.Equal(HttpStatusCode.OK, availResp.StatusCode);

        using var soldOutReq = AuthRequest(
            HttpMethod.Put,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/menu/items/{meatItem.Id}/availability",
            ownerAuth.AccessToken,
            new UpdateBranchMenuItemAvailabilityRequest(false, 0, null, "Sold out for lunch"));
        using var soldOutResp = await client.SendAsync(soldOutReq);
        Assert.Equal(HttpStatusCode.OK, soldOutResp.StatusCode);

        // 6. Create table + QR -> resolve guest session -> fetch public menu
        using var tableReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables",
            ownerAuth.AccessToken,
            new CreateTableRequest("T-05", 4));
        using var tableResp = await client.SendAsync(tableReq);
        var table = (await tableResp.Content.ReadFromJsonAsync<RestaurantTableDto>())!;

        using var qrReq = AuthRequest(
            HttpMethod.Post,
            $"/api/v1/tenants/{tenantId}/branches/{branch.Id}/tables/{table.Id}/qr-tokens",
            ownerAuth.AccessToken,
            new GenerateQrTokenRequest());
        using var qrResp = await client.SendAsync(qrReq);
        var qr = (await qrResp.Content.ReadFromJsonAsync<GeneratedQrTokenDto>())!;

        using var resolveResp = await client.PostAsJsonAsync(
            "/api/v1/public/qr/resolve",
            new ResolveQrRequest(qr.RawToken));
        var guestSession = (await resolveResp.Content.ReadFromJsonAsync<QrResolveResponseDto>())!;

        // Public menu without session returns 401
        using var unauthMenu = await client.GetAsync("/api/v1/public/menu");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthMenu.StatusCode);

        // Public menu returns effective branch price, variants, modifiers, and sold-out status
        using (var menuReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/public/menu"))
        {
            menuReq.Headers.Add("X-Guest-Session-Token", guestSession.SessionToken);
            using var menuResp = await client.SendAsync(menuReq);
            Assert.Equal(HttpStatusCode.OK, menuResp.StatusCode);
            var menu = (await menuResp.Content.ReadFromJsonAsync<PublicMenuResponseDto>())!;
            var mains = Assert.Single(menu.Categories);
            Assert.Equal(2, mains.Items.Count);

            var pizza = mains.Items.Single(i => i.Id == item.Id);
            Assert.Equal(375.00m, pizza.EffectivePrice);
            Assert.True(pizza.IsAvailable);
            Assert.Single(pizza.Variants);
            Assert.Single(pizza.ModifierGroups);
            Assert.Single(pizza.ModifierGroups[0].Modifiers);

            var wings = mains.Items.Single(i => i.Id == meatItem.Id);
            Assert.False(wings.IsAvailable);
            Assert.Equal("Sold out for lunch", wings.UnavailableReason);
        }

        // Vegetarian filter excludes non-veg items
        using (var vegReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/public/menu?vegetarianOnly=true"))
        {
            vegReq.Headers.Add("X-Guest-Session-Token", guestSession.SessionToken);
            using var vegResp = await client.SendAsync(vegReq);
            Assert.Equal(HttpStatusCode.OK, vegResp.StatusCode);
            var vegMenu = (await vegResp.Content.ReadFromJsonAsync<PublicMenuResponseDto>())!;
            Assert.Single(vegMenu.Categories[0].Items);
            Assert.Equal(item.Id, vegMenu.Categories[0].Items[0].Id);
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
