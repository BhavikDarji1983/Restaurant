using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Menu;

namespace RestaurantOrdering.Infrastructure.Menu.Import;

public sealed class ExcelMenuImportParser : IMenuImportFileParser
{
    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly byte[] Ole2Header = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private readonly MenuImportOptions _options;

    public ExcelMenuImportParser(IOptions<MenuImportOptions> options)
    {
        _options = options.Value;
    }

    public bool CanHandle(string extension, string contentType) =>
        extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".xls", StringComparison.OrdinalIgnoreCase) ||
        contentType.Equals("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", StringComparison.OrdinalIgnoreCase) ||
        contentType.Equals("application/vnd.ms-excel", StringComparison.OrdinalIgnoreCase);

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

        if (bytes.Length >= Ole2Header.Length && bytes.AsSpan(0, Ole2Header.Length).SequenceEqual(Ole2Header))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = [
                    "Legacy binary .xls files require the optional ExcelDataReader package. Please re-save the workbook as .xlsx or .csv and upload again."
                ]
            });
        }

        if (bytes.Length < 4 || bytes[0] != (byte)'P' || bytes[1] != (byte)'K')
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = ["The uploaded Excel file appears corrupted or is not a valid .xlsx workbook."]
            });
        }

        List<IReadOnlyList<string>> tableRows;
        try
        {
            using var zipStream = new MemoryStream(bytes);
            using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: false);
            tableRows = ReadFirstWorksheet(archive);
        }
        catch (InvalidDataException)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = ["Could not read the .xlsx archive. Ensure the file is not password-protected or corrupted."]
            });
        }

        var warnings = new List<string>();
        var rows = MenuImportTextParser.ParseTabularRows(tableRows, _options.MaxRows, warnings);
        var requiresReview = rows.Count == 0 || rows.Any(r => r.ValidationErrors.Count > 0) || warnings.Count > 0;

        return new MenuImportPreviewResponseDto(
            fileName,
            "excel",
            "excel-openxml",
            requiresReview,
            warnings,
            rows);
    }

    private static List<IReadOnlyList<string>> ReadFirstWorksheet(ZipArchive archive)
    {
        var sharedStrings = ReadSharedStrings(archive);

        var sheetEntry = archive.Entries
            .Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) &&
                        e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault()
            ?? throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = ["No worksheet was found inside the .xlsx workbook."]
            });

        using var stream = sheetEntry.Open();
        var doc = XDocument.Load(stream);
        var rowElements = doc.Descendants(MainNs + "sheetData").Elements(MainNs + "row");

        var rows = new List<IReadOnlyList<string>>();
        foreach (var rowEl in rowElements)
        {
            var cells = new SortedDictionary<int, string>();
            var maxColIndex = -1;

            foreach (var cellEl in rowEl.Elements(MainNs + "c"))
            {
                var cellRef = cellEl.Attribute("r")?.Value;
                var colIndex = string.IsNullOrEmpty(cellRef) ? maxColIndex + 1 : ParseColumnIndex(cellRef);
                if (colIndex > maxColIndex)
                {
                    maxColIndex = colIndex;
                }

                cells[colIndex] = ReadCellValue(cellEl, sharedStrings);
            }

            if (maxColIndex < 0)
            {
                continue;
            }

            var values = new List<string>(maxColIndex + 1);
            for (var c = 0; c <= maxColIndex; c++)
            {
                values.Add(cells.TryGetValue(c, out var v) ? v : string.Empty);
            }

            rows.Add(values);
        }

        return rows;
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName, "xl/sharedStrings.xml", StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return [];
        }

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        var result = new List<string>();
        foreach (var si in doc.Descendants(MainNs + "si"))
        {
            var text = string.Concat(si.Descendants(MainNs + "t").Select(t => t.Value));
            result.Add(text);
        }

        return result;
    }

    private static string ReadCellValue(XElement cellEl, IReadOnlyList<string> sharedStrings)
    {
        var type = cellEl.Attribute("t")?.Value;
        if (string.Equals(type, "inlineStr", StringComparison.OrdinalIgnoreCase))
        {
            return string.Concat(cellEl.Descendants(MainNs + "t").Select(t => t.Value));
        }

        var rawValue = cellEl.Element(MainNs + "v")?.Value;
        if (rawValue is null)
        {
            return string.Empty;
        }

        if (string.Equals(type, "s", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(rawValue, out var sharedIdx) &&
            sharedIdx >= 0 &&
            sharedIdx < sharedStrings.Count)
        {
            return sharedStrings[sharedIdx];
        }

        if (string.Equals(type, "b", StringComparison.OrdinalIgnoreCase))
        {
            return rawValue == "1" ? "true" : "false";
        }

        return rawValue;
    }

    private static int ParseColumnIndex(string cellRef)
    {
        var index = 0;
        foreach (var ch in cellRef)
        {
            if (char.IsLetter(ch))
            {
                index = index * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            }
            else
            {
                break;
            }
        }

        return Math.Max(0, index - 1);
    }
}
