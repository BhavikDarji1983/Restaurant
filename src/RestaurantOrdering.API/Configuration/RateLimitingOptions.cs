namespace RestaurantOrdering.API.Configuration;

public static class RateLimitingPolicies
{
    public const string Auth = "auth";
    public const string PublicOrdering = "public-ordering";
    public const string Webhook = "webhook";
}

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public bool Enabled { get; set; } = true;
    public int WindowSeconds { get; set; } = 60;
    public int AuthPermitLimit { get; set; } = 30;
    public int PublicPermitLimit { get; set; } = 120;
    public int WebhookPermitLimit { get; set; } = 120;
}
