using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Menu;

namespace RestaurantOrdering.Infrastructure.Menu.Import;

public sealed class ImageMenuImportParser : IMenuImportFileParser
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/jpg", "image/png", "image/webp"
    };

    private readonly MenuAiExtractionClient _aiClient;

    public ImageMenuImportParser(MenuAiExtractionClient aiClient)
    {
        _aiClient = aiClient;
    }

    public bool CanHandle(string extension, string contentType) =>
        AllowedExtensions.Contains(extension) || AllowedContentTypes.Contains(contentType);

    public async Task<MenuImportPreviewResponseDto> ParseAsync(
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        if (!HasValidImageSignature(bytes))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = ["The uploaded image file is unreadable, corrupted, or not a valid JPEG/PNG/WebP image."]
            });
        }

        var normalizedMime = NormalizeMime(Path.GetExtension(fileName), contentType);
        if (!_aiClient.IsConfigured)
        {
            return new MenuImportPreviewResponseDto(
                fileName,
                "image",
                "unconfigured-ocr",
                RequiresManualReview: true,
                Warnings: [
                    "Image menu extraction requires an OCR/AI Vision provider. Set MenuImport__Ai__Provider ('Gemini' or 'OpenAI'), MenuImport__Ai__ApiKey, and optionally MenuImport__Ai__Model in environment variables or user-secrets. You can also add rows manually in the preview table below."
                ],
                Rows: []);
        }

        var (rows, warnings) = await _aiClient.ExtractAsync(bytes, normalizedMime, cancellationToken);
        return new MenuImportPreviewResponseDto(
            fileName,
            "image",
            $"ai-vision:{_aiClient.ProviderName.ToLowerInvariant()}",
            RequiresManualReview: true,
            warnings,
            rows);
    }

    private static bool HasValidImageSignature(byte[] bytes)
    {
        if (bytes.Length < 12)
        {
            return false;
        }

        // JPEG: FF D8 FF
        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return true;
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
        {
            return true;
        }

        // WebP: RIFF....WEBP
        if (bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F' &&
            bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P')
        {
            return true;
        }

        return false;
    }

    private static string NormalizeMime(string ext, string contentType)
    {
        if (!string.IsNullOrWhiteSpace(contentType) && AllowedContentTypes.Contains(contentType))
        {
            return string.Equals(contentType, "image/jpg", StringComparison.OrdinalIgnoreCase)
                ? "image/jpeg"
                : contentType.ToLowerInvariant();
        }

        return ext.ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };
    }
}
