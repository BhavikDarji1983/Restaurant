using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace RestaurantOrdering.Infrastructure.Tables;

public sealed class QrOptions
{
    public const string SectionName = "Qr";
    public string WebScanBaseUrl { get; init; } = "http://localhost:5173";
}

internal static class OpaqueTokenGenerator
{
    public static string GenerateHighEntropyToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Base64UrlEncoder.Encode(bytes);
    }

    public static string ComputeSha256Hex(string rawToken)
    {
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public static string CreateHint(string rawToken)
    {
        return rawToken.Length <= 6 ? rawToken : $"{rawToken[..6]}...";
    }
}
