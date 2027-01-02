using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Features.Menu;

namespace RestaurantOrdering.Infrastructure.Menu.Import;

public sealed class MenuAiExtractionClient
{
    private const string ExtractionPrompt =
        """
        Extract all menu items from the attached restaurant menu document or image.
        Return ONLY valid JSON matching this schema with no markdown fences:
        {
          "items": [
            {
              "categoryName": "string",
              "itemName": "string",
              "description": "string or null",
              "price": 12.50,
              "sku": "string or null",
              "isVegetarian": false,
              "isVegan": false,
              "isGlutenFree": false,
              "isSpicy": false,
              "allergenInfo": "string or null",
              "isAvailable": true
            }
          ]
        }
        Use null for price if unreadable. Do not invent items that are not in the document.
        """;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MenuImportOptions _options;
    private readonly ILogger<MenuAiExtractionClient> _logger;

    public MenuAiExtractionClient(
        IHttpClientFactory httpClientFactory,
        IOptions<MenuImportOptions> options,
        ILogger<MenuAiExtractionClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConfigured => _options.Ai.IsConfigured;

    public string ProviderName => _options.Ai.Provider.Trim();

    public async Task<(IReadOnlyList<MenuImportRowDto> Rows, IReadOnlyList<string> Warnings)> ExtractAsync(
        byte[] fileBytes,
        string contentType,
        CancellationToken cancellationToken)
    {
        if (!_options.Ai.IsConfigured)
        {
            return ([], [
                "No OCR/AI extraction provider is configured. Set MenuImport__Ai__Provider ('Gemini' or 'OpenAI') and MenuImport__Ai__ApiKey via environment variables or user-secrets to extract items from images or scanned PDFs."
            ]);
        }

        var provider = _options.Ai.Provider.Trim().ToLowerInvariant();
        try
        {
            var rawJson = provider switch
            {
                "gemini" => await CallGeminiAsync(fileBytes, contentType, cancellationToken),
                "openai" => await CallOpenAiCompatibleAsync(fileBytes, contentType, cancellationToken),
                _ => throw new InvalidOperationException($"Unsupported MenuImport:Ai:Provider '{_options.Ai.Provider}'.")
            };

            return ParseAiJson(rawJson, _options.MaxRows);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI menu extraction failed using provider {Provider}.", _options.Ai.Provider);
            return ([], [$"AI menu extraction failed ({_options.Ai.Provider}): {ex.Message}"]);
        }
    }

    private async Task<string> CallGeminiAsync(
        byte[] fileBytes,
        string contentType,
        CancellationToken cancellationToken)
    {
        var model = string.IsNullOrWhiteSpace(_options.Ai.Model) ? "gemini-2.0-flash" : _options.Ai.Model.Trim();
        var baseUrl = string.IsNullOrWhiteSpace(_options.Ai.BaseUrl)
            ? "https://generativelanguage.googleapis.com"
            : _options.Ai.BaseUrl.TrimEnd('/');
        var url = $"{baseUrl}/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(_options.Ai.ApiKey!)}";

        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new object[]
                    {
                        new { text = ExtractionPrompt },
                        new
                        {
                            inline_data = new
                            {
                                mime_type = contentType,
                                data = Convert.ToBase64String(fileBytes)
                            }
                        }
                    }
                }
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                temperature = 0
            }
        };

        using var client = _httpClientFactory.CreateClient("MenuImportAi");
        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(url, content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"HTTP {(int)response.StatusCode}: provider rejected request.");
        }

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? "{}";
    }

    private async Task<string> CallOpenAiCompatibleAsync(
        byte[] fileBytes,
        string contentType,
        CancellationToken cancellationToken)
    {
        var model = string.IsNullOrWhiteSpace(_options.Ai.Model) ? "gpt-4o-mini" : _options.Ai.Model.Trim();
        var baseUrl = string.IsNullOrWhiteSpace(_options.Ai.BaseUrl)
            ? "https://api.openai.com"
            : _options.Ai.BaseUrl.TrimEnd('/');
        var url = $"{baseUrl}/v1/chat/completions";
        var dataUrl = $"data:{contentType};base64,{Convert.ToBase64String(fileBytes)}";

        var payload = new
        {
            model,
            temperature = 0,
            response_format = new { type = "json_object" },
            messages = new[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = ExtractionPrompt },
                        new { type = "image_url", image_url = new { url = dataUrl } }
                    }
                }
            }
        };

        using var client = _httpClientFactory.CreateClient("MenuImportAi");
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.Ai.ApiKey);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(req, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"HTTP {(int)response.StatusCode}: provider rejected request.");
        }

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? "{}";
    }

    private static (IReadOnlyList<MenuImportRowDto> Rows, IReadOnlyList<string> Warnings) ParseAiJson(
        string rawJson,
        int maxRows)
    {
        var warnings = new List<string>();
        var cleaned = rawJson.Trim();
        if (cleaned.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewLine = cleaned.IndexOf('\n');
            if (firstNewLine >= 0)
            {
                cleaned = cleaned[(firstNewLine + 1)..];
            }
            if (cleaned.EndsWith("```", StringComparison.Ordinal))
            {
                cleaned = cleaned[..^3];
            }
            cleaned = cleaned.Trim();
        }

        using var doc = JsonDocument.Parse(cleaned);
        if (!doc.RootElement.TryGetProperty("items", out var itemsEl) || itemsEl.ValueKind != JsonValueKind.Array)
        {
            warnings.Add("AI extractor did not return an 'items' array. You can add rows manually below.");
            return ([], warnings);
        }

        var rows = new List<MenuImportRowDto>();
        var rowNum = 1;
        foreach (var el in itemsEl.EnumerateArray())
        {
            if (rows.Count >= maxRows)
            {
                warnings.Add($"Only the first {maxRows} extracted items were loaded.");
                break;
            }

            decimal? price = null;
            if (el.TryGetProperty("price", out var priceEl))
            {
                if (priceEl.ValueKind == JsonValueKind.Number && priceEl.TryGetDecimal(out var num))
                {
                    price = decimal.Round(num, 2, MidpointRounding.AwayFromZero);
                }
                else if (priceEl.ValueKind == JsonValueKind.String)
                {
                    price = MenuImportTextParser.TryParsePrice(priceEl.GetString());
                }
            }

            static string? GetStr(JsonElement obj, string prop) =>
                obj.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

            static bool GetBool(JsonElement obj, string prop, bool fallback = false) =>
                obj.TryGetProperty(prop, out var v) && (v.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    ? v.GetBoolean()
                    : fallback;

            rows.Add(MenuImportTextParser.BuildValidatedRow(
                rowNum++,
                GetStr(el, "categoryName"),
                GetStr(el, "itemName"),
                GetStr(el, "description"),
                price,
                GetStr(el, "sku"),
                GetBool(el, "isVegetarian"),
                GetBool(el, "isVegan"),
                GetBool(el, "isGlutenFree"),
                GetBool(el, "isSpicy"),
                GetStr(el, "allergenInfo"),
                GetBool(el, "isAvailable", true)));
        }

        return (rows, warnings);
    }
}
