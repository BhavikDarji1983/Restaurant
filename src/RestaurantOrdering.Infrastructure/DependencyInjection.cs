using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Onboarding;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Application.Features.Payments;
using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Application.Features.PublicSessions;
using RestaurantOrdering.Application.Features.Reporting;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Infrastructure.Identity;
using RestaurantOrdering.Infrastructure.Menu;
using RestaurantOrdering.Infrastructure.Menu.Import;
using RestaurantOrdering.Infrastructure.Ordering;
using RestaurantOrdering.Infrastructure.Payments;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Reporting;
using RestaurantOrdering.Infrastructure.Storage;
using RestaurantOrdering.Infrastructure.Tables;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection must be configured for PostgreSQL.");
        }

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.Configure<QrOptions>(configuration.GetSection(QrOptions.SectionName));
        services.Configure<ImageStorageOptions>(configuration.GetSection(ImageStorageOptions.SectionName));
        services.Configure<MenuImportOptions>(configuration.GetSection(MenuImportOptions.SectionName));
        services.Configure<RazorpayOptions>(configuration.GetSection(RazorpayOptions.SectionName));
        services.AddHttpClient("Razorpay");
        services.AddHttpClient("MenuImportAi", client => client.Timeout = TimeSpan.FromSeconds(45));

        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        var imageProvider = configuration.GetValue<string>($"{ImageStorageOptions.SectionName}:Provider");
        if (string.Equals(imageProvider, "AzureBlob", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IImageStorageService, AzureBlobImageStorageService>();
            services.AddSingleton<IBrochureAssetStorageService, AzureBlobBrochureAssetStorageService>();
        }
        else
        {
            services.AddSingleton<IImageStorageService, LocalFileImageStorageService>();
            services.AddSingleton<IBrochureAssetStorageService, LocalFileBrochureAssetStorageService>();
        }

        services.AddSingleton<IPaymentGateway, RazorpayPaymentGateway>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITenantScopeGuard, TenantScopeGuard>();
        services.AddScoped<ITenantAccessService, TenantAccessService>();
        services.AddScoped<IOnboardingService, OnboardingService>();
        services.AddScoped<IRestaurantManagementService, RestaurantManagementService>();
        services.AddScoped<ITableQrService, TableQrService>();
        services.AddScoped<IGuestSessionResolver, GuestSessionResolver>();
        services.AddScoped<IPublicQrSessionService, PublicQrSessionService>();
        services.AddScoped<IMenuManagementService, MenuManagementService>();
        services.AddScoped<MenuAiExtractionClient>();
        services.AddScoped<IMenuImportFileParser, CsvMenuImportParser>();
        services.AddScoped<IMenuImportFileParser, ExcelMenuImportParser>();
        services.AddScoped<IMenuImportFileParser, PdfMenuImportParser>();
        services.AddScoped<IMenuImportFileParser, ImageMenuImportParser>();
        services.AddScoped<IMenuImportService, MenuImportService>();
        services.AddScoped<IMenuBrochureService, MenuBrochureService>();
        services.AddScoped<IBranchMenuAvailabilityService, BranchMenuAvailabilityService>();
        services.AddScoped<IPublicMenuService, PublicMenuService>();
        services.AddScoped<ICartValidationService, CartValidationService>();
        services.TryAddScoped<IOrderRealtimeNotifier, NullOrderRealtimeNotifier>();
        services.AddScoped<IGuestOrderService, OrderService>();
        services.AddScoped<IBranchOrderService, OrderService>();
        services.AddScoped<IGuestPaymentService, PaymentService>();
        services.AddScoped<IBranchPaymentService, PaymentService>();
        services.AddScoped<IPaymentWebhookService, PaymentService>();
        services.AddScoped<IReportingService, ReportingService>();

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>(
                name: "postgresql",
                tags: ["ready"]);

        return services;
    }
}
