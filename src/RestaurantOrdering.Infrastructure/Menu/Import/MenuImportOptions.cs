namespace RestaurantOrdering.Infrastructure.Menu.Import;

public sealed class MenuImportOptions
{
    public const string SectionName = "MenuImport";

    public long MaxFileSizeBytes { get; init; } = 10 * 1024 * 1024;
    public int MaxRows { get; init; } = 500;
    public MenuImportAiOptions Ai { get; init; } = new();
}

public sealed class MenuImportAiOptions
{
    /// <summary>
    /// Supported values: "None", "Gemini", "OpenAI".
    /// </summary>
    public string Provider { get; init; } = "None";

    public string? ApiKey { get; init; }
    public string? Model { get; init; }
    public string? BaseUrl { get; init; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ApiKey) &&
        !string.IsNullOrWhiteSpace(Provider) &&
        !string.Equals(Provider.Trim(), "None", StringComparison.OrdinalIgnoreCase);
}
