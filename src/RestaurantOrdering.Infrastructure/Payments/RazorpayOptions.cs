namespace RestaurantOrdering.Infrastructure.Payments;

public sealed class RazorpayOptions
{
    public const string SectionName = "Payments:Razorpay";

    public bool Enabled { get; set; }
    public string? KeyId { get; set; }
    public string? KeySecret { get; set; }
    public string? WebhookSecret { get; set; }
    public string BaseUrl { get; set; } = "https://api.razorpay.com/v1/";
}
