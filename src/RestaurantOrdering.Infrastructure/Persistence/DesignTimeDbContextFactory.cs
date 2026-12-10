using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace RestaurantOrdering.Infrastructure.Persistence;

/// <summary>
/// Design-time factory used by EF Core CLI tooling for generating and applying migrations.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    private const string ApiUserSecretsId = "3778f9a5-b026-4f82-95c3-1b06063d5098";

    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? TryReadUserSecretConnectionString();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            // Design-time migration generation does not open a connection unless updating the database.
            connectionString = "Host=localhost;Port=5432;Database=restaurant_ordering_design";
        }

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName));

        return new AppDbContext(optionsBuilder.Options, TimeProvider.System);
    }

    private static string? TryReadUserSecretConnectionString()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            return null;
        }

        var secretsPath = Path.Combine(appData, "Microsoft", "UserSecrets", ApiUserSecretsId, "secrets.json");
        if (!File.Exists(secretsPath))
        {
            return null;
        }

        using var stream = File.OpenRead(secretsPath);
        using var document = JsonDocument.Parse(stream);
        if (document.RootElement.TryGetProperty("ConnectionStrings:DefaultConnection", out var flatValue) &&
            flatValue.ValueKind == JsonValueKind.String)
        {
            return flatValue.GetString();
        }

        if (document.RootElement.TryGetProperty("ConnectionStrings", out var section) &&
            section.ValueKind == JsonValueKind.Object &&
            section.TryGetProperty("DefaultConnection", out var nestedValue) &&
            nestedValue.ValueKind == JsonValueKind.String)
        {
            return nestedValue.GetString();
        }

        return null;
    }
}
