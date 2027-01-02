using System.Text;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Features.Menu;

namespace RestaurantOrdering.Infrastructure.Menu.Import;

public sealed class CsvMenuImportParser : IMenuImportFileParser
{
    private readonly MenuImportOptions _options;

    public CsvMenuImportParser(IOptions<MenuImportOptions> options)
    {
        _options = options.Value;
    }

    public bool CanHandle(string extension, string contentType) =>
        string.Equals(extension, ".csv", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(contentType, "text/csv", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(contentType, "application/csv", StringComparison.OrdinalIgnoreCase);

    public async Task<MenuImportPreviewResponseDto> ParseAsync(
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var csvText = await reader.ReadToEndAsync(cancellationToken);

        var tableRows = ParseCsv(csvText);
        var warnings = new List<string>();
        var rows = MenuImportTextParser.ParseTabularRows(tableRows, _options.MaxRows, warnings);

        var requiresReview = rows.Count == 0 || rows.Any(r => r.ValidationErrors.Count > 0) || warnings.Count > 0;

        return new MenuImportPreviewResponseDto(
            fileName,
            "csv",
            "csv-rfc4180",
            requiresReview,
            warnings,
            rows);
    }

    public static List<IReadOnlyList<string>> ParseCsv(string input)
    {
        var result = new List<IReadOnlyList<string>>();
        var currentRow = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < input.Length && input[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                currentRow.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r')
            {
                if (i + 1 < input.Length && input[i + 1] == '\n')
                {
                    i++;
                }

                currentRow.Add(field.ToString());
                field.Clear();
                result.Add(currentRow);
                currentRow = [];
            }
            else if (c == '\n')
            {
                currentRow.Add(field.ToString());
                field.Clear();
                result.Add(currentRow);
                currentRow = [];
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(field.ToString());
            result.Add(currentRow);
        }

        return result;
    }
}
