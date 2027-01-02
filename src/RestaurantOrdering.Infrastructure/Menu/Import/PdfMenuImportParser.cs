using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Menu;

namespace RestaurantOrdering.Infrastructure.Menu.Import;

public sealed partial class PdfMenuImportParser : IMenuImportFileParser
{
    private static readonly byte[] PdfHeader = "%PDF"u8.ToArray();
    private readonly MenuImportOptions _options;
    private readonly MenuAiExtractionClient _aiClient;

    public PdfMenuImportParser(
        IOptions<MenuImportOptions> options,
        MenuAiExtractionClient aiClient)
    {
        _options = options.Value;
        _aiClient = aiClient;
    }

    public bool CanHandle(string extension, string contentType) =>
        extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase) ||
        contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase);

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

        if (bytes.Length < PdfHeader.Length || !bytes.AsSpan(0, PdfHeader.Length).SequenceEqual(PdfHeader))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = ["The uploaded file is not a valid PDF document."]
            });
        }

        var warnings = new List<string>();
        if (_aiClient.IsConfigured)
        {
            var (aiRows, aiWarnings) = await _aiClient.ExtractAsync(bytes, "application/pdf", cancellationToken);
            warnings.AddRange(aiWarnings);
            if (aiRows.Count > 0)
            {
                return new MenuImportPreviewResponseDto(
                    fileName,
                    "pdf",
                    $"ai-vision:{_aiClient.ProviderName.ToLowerInvariant()}",
                    RequiresManualReview: true,
                    warnings,
                    aiRows);
            }
        }

        var extractedText = ExtractTextFromPdfStreams(bytes);
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            if (!_aiClient.IsConfigured)
            {
                warnings.Add(
                    "No selectable text was found in this PDF (it may be scanned/image-only). Configure MenuImport__Ai__Provider ('Gemini' or 'OpenAI') and MenuImport__Ai__ApiKey via environment variables or user-secrets for OCR/AI extraction, or add rows manually below.");
            }
            else
            {
                warnings.Add("Could not extract readable menu text from this PDF. Please review or add items manually below.");
            }

            return new MenuImportPreviewResponseDto(
                fileName,
                "pdf",
                _aiClient.IsConfigured ? "pdf-text" : "pdf-text-no-ocr",
                RequiresManualReview: true,
                warnings,
                []);
        }

        var rows = MenuImportTextParser.ParseUnstructuredText(extractedText, _options.MaxRows, warnings);
        if (rows.Count == 0)
        {
            warnings.Add("Text was found in the PDF, but no item + price lines matched automatically. Please add items manually or configure MenuImport__Ai for layout-aware extraction.");
        }
        else
        {
            warnings.Add("PDF extraction is heuristic — please review categories, item names, and prices before confirming.");
        }

        return new MenuImportPreviewResponseDto(
            fileName,
            "pdf",
            "pdf-text",
            RequiresManualReview: true,
            warnings,
            rows);
    }

    public static string ExtractTextFromPdfStreams(byte[] pdfBytes)
    {
        var latin1 = Encoding.Latin1.GetString(pdfBytes);
        var sb = new StringBuilder();

        foreach (Match streamMatch in StreamRegex().Matches(latin1))
        {
            var startIndex = streamMatch.Index + streamMatch.Length;
            var endIndex = latin1.IndexOf("endstream", startIndex, StringComparison.Ordinal);
            if (endIndex <= startIndex)
            {
                continue;
            }

            // Trim trailing newline before endstream
            var len = endIndex - startIndex;
            while (len > 0 && (pdfBytes[startIndex + len - 1] == (byte)'\n' || pdfBytes[startIndex + len - 1] == (byte)'\r'))
            {
                len--;
            }

            if (len <= 0)
            {
                continue;
            }

            var headerSlice = latin1[Math.Max(0, streamMatch.Index - 200)..streamMatch.Index];
            string decodedContent;
            if (headerSlice.Contains("/FlateDecode", StringComparison.OrdinalIgnoreCase))
            {
                decodedContent = TryInflateZlib(pdfBytes, startIndex, len) ?? string.Empty;
            }
            else
            {
                decodedContent = Encoding.Latin1.GetString(pdfBytes, startIndex, len);
            }

            if (string.IsNullOrEmpty(decodedContent))
            {
                continue;
            }

            foreach (var line in ExtractPdfTextOperators(decodedContent))
            {
                sb.AppendLine(line);
            }
        }

        return sb.ToString();
    }

    private static string? TryInflateZlib(byte[] bytes, int offset, int length)
    {
        try
        {
            using var ms = new MemoryStream(bytes, offset, length);
            using var zlib = new ZLibStream(ms, CompressionMode.Decompress);
            using var reader = new StreamReader(zlib, Encoding.Latin1);
            return reader.ReadToEnd();
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> ExtractPdfTextOperators(string content)
    {
        foreach (Match tjMatch in TjArrayRegex().Matches(content))
        {
            var parts = PdfLiteralRegex().Matches(tjMatch.Groups[1].Value)
                .Select(m => UnescapePdfString(m.Groups[1].Value));
            var combined = string.Concat(parts).Trim();
            if (!string.IsNullOrWhiteSpace(combined))
            {
                yield return combined;
            }
        }

        foreach (Match singleMatch in TjSingleRegex().Matches(content))
        {
            var text = UnescapePdfString(singleMatch.Groups[1].Value).Trim();
            if (!string.IsNullOrWhiteSpace(text))
            {
                yield return text;
            }
        }
    }

    private static string UnescapePdfString(string input) =>
        input.Replace("\\(", "(")
             .Replace("\\)", ")")
             .Replace("\\\\", "\\")
             .Replace("\\n", " ")
             .Replace("\\r", " ")
             .Replace("\\t", " ");

    [GeneratedRegex(@"stream\r?\n")]
    private static partial Regex StreamRegex();

    [GeneratedRegex(@"\[(.*?)\]\s*TJ", RegexOptions.Singleline)]
    private static partial Regex TjArrayRegex();

    [GeneratedRegex(@"\(((?:\\.|[^\\()])*)\)\s*Tj")]
    private static partial Regex TjSingleRegex();

    [GeneratedRegex(@"\(((?:\\.|[^\\()])*)\)")]
    private static partial Regex PdfLiteralRegex();
}
