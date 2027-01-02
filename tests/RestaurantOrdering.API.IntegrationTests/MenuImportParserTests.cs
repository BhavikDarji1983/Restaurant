using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Infrastructure.Menu.Import;

namespace RestaurantOrdering.API.IntegrationTests;

public sealed class MenuImportParserTests
{
    private static readonly IOptions<MenuImportOptions> DefaultOptions = Options.Create(new MenuImportOptions());

    [Fact]
    public async Task CsvMenuImportParser_ParsesAliasesPricesQuotesAndFlagsInvalidRows()
    {
        var csv =
            "Section,Dish Name,Details,Rate,Vegetarian,Vegan,GF,Spicy,Available\r\n" +
            "Starters,Paneer Tikka,\"Charred cottage cheese, mint dip\",₹250.50,yes,no,yes,yes,available\r\n" +
            "Mains,Mystery Dish,Missing price,,no,no,no,no,yes\r\n";

        var parser = new CsvMenuImportParser(DefaultOptions);
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));

        var preview = await parser.ParseAsync(stream, "menu.csv", "text/csv", stream.Length, CancellationToken.None);

        Assert.Equal("csv", preview.SourceType);
        Assert.Equal(2, preview.Rows.Count);
        Assert.True(preview.RequiresManualReview);

        var first = preview.Rows[0];
        Assert.Equal("Starters", first.CategoryName);
        Assert.Equal("Paneer Tikka", first.ItemName);
        Assert.Equal("Charred cottage cheese, mint dip", first.Description);
        Assert.Equal(250.50m, first.Price);
        Assert.True(first.IsVegetarian);
        Assert.False(first.IsVegan);
        Assert.True(first.IsGlutenFree);
        Assert.True(first.IsSpicy);
        Assert.True(first.IsAvailable);
        Assert.Empty(first.ValidationErrors);

        var second = preview.Rows[1];
        Assert.NotEmpty(second.ValidationErrors);
    }

    [Fact]
    public async Task ExcelMenuImportParser_ParsesOpenXmlWorkbook_AndRejectsLegacyOrCorruptFiles()
    {
        var parser = new ExcelMenuImportParser(DefaultOptions);

        // Build a valid minimal OpenXML .xlsx in memory
        var xlsxBytes = BuildMinimalXlsx();
        await using (var stream = new MemoryStream(xlsxBytes))
        {
            var preview = await parser.ParseAsync(
                stream,
                "sample.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                xlsxBytes.Length,
                CancellationToken.None);

            Assert.Equal("excel", preview.SourceType);
            Assert.Equal("excel-openxml", preview.ExtractorUsed);
            Assert.Single(preview.Rows);
            Assert.Equal("Drinks", preview.Rows[0].CategoryName);
            Assert.Equal("Mango Lassi", preview.Rows[0].ItemName);
            Assert.Equal(120.00m, preview.Rows[0].Price);
            Assert.Empty(preview.Rows[0].ValidationErrors);
        }

        // Legacy OLE2 .xls header returns actionable error
        var oleBytes = new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0x00, 0x00 };
        await using (var oleStream = new MemoryStream(oleBytes))
        {
            await Assert.ThrowsAsync<AppValidationException>(() =>
                parser.ParseAsync(oleStream, "legacy.xls", "application/vnd.ms-excel", oleBytes.Length, CancellationToken.None));
        }

        // Corrupted bytes return validation error
        var badBytes = Encoding.UTF8.GetBytes("not an excel file");
        await using (var badStream = new MemoryStream(badBytes))
        {
            await Assert.ThrowsAsync<AppValidationException>(() =>
                parser.ParseAsync(badStream, "corrupt.xlsx", "application/octet-stream", badBytes.Length, CancellationToken.None));
        }
    }

    [Fact]
    public async Task PdfMenuImportParser_ExtractsTextStream_AndWarnsWhenEmptyWithoutAiKey()
    {
        var aiClient = new MenuAiExtractionClient(
            new DummyHttpClientFactory(),
            DefaultOptions,
            NullLogger<MenuAiExtractionClient>.Instance);
        var parser = new PdfMenuImportParser(DefaultOptions, aiClient);

        var pdfWithText = Encoding.Latin1.GetBytes(
            "%PDF-1.4\n1 0 obj\n<< /Length 64 >>\nstream\nBT\n(MAINS) Tj\n(Butter Chicken 340.00) Tj\nET\nendstream\nendobj\n%%EOF");
        await using (var stream = new MemoryStream(pdfWithText))
        {
            var preview = await parser.ParseAsync(stream, "menu.pdf", "application/pdf", pdfWithText.Length, CancellationToken.None);
            Assert.Equal("pdf", preview.SourceType);
            Assert.Single(preview.Rows);
            Assert.Equal("MAINS", preview.Rows[0].CategoryName);
            Assert.Equal("Butter Chicken", preview.Rows[0].ItemName);
            Assert.Equal(340.00m, preview.Rows[0].Price);
        }

        var emptyPdf = Encoding.Latin1.GetBytes("%PDF-1.4\n%%EOF");
        await using (var emptyStream = new MemoryStream(emptyPdf))
        {
            var preview = await parser.ParseAsync(emptyStream, "scan.pdf", "application/pdf", emptyPdf.Length, CancellationToken.None);
            Assert.Empty(preview.Rows);
            Assert.True(preview.RequiresManualReview);
            Assert.Contains(preview.Warnings, w => w.Contains("MenuImport__Ai", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task ImageMenuImportParser_ValidatesSignature_AndHandlesMissingAiConfigCleanly()
    {
        var aiClient = new MenuAiExtractionClient(
            new DummyHttpClientFactory(),
            DefaultOptions,
            NullLogger<MenuAiExtractionClient>.Instance);
        var parser = new ImageMenuImportParser(aiClient);

        // Valid PNG magic header
        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        await using (var pngStream = new MemoryStream(pngHeader))
        {
            var preview = await parser.ParseAsync(pngStream, "menu.png", "image/png", pngHeader.Length, CancellationToken.None);
            Assert.Equal("image", preview.SourceType);
            Assert.Equal("unconfigured-ocr", preview.ExtractorUsed);
            Assert.True(preview.RequiresManualReview);
            Assert.Contains(preview.Warnings, w => w.Contains("MenuImport__Ai__ApiKey", StringComparison.OrdinalIgnoreCase));
        }

        var invalidBytes = Encoding.UTF8.GetBytes("definitely not an image");
        await using (var badStream = new MemoryStream(invalidBytes))
        {
            await Assert.ThrowsAsync<AppValidationException>(() =>
                parser.ParseAsync(badStream, "bad.png", "image/png", invalidBytes.Length, CancellationToken.None));
        }
    }

    private static byte[] BuildMinimalXlsx()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var sharedEntry = archive.CreateEntry("xl/sharedStrings.xml");
            using (var writer = new StreamWriter(sharedEntry.Open(), Encoding.UTF8))
            {
                writer.Write(
                    """
                    <?xml version="1.0" encoding="UTF-8"?>
                    <sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" count="5" uniqueCount="5">
                      <si><t>Category</t></si>
                      <si><t>Item Name</t></si>
                      <si><t>Price</t></si>
                      <si><t>Drinks</t></si>
                      <si><t>Mango Lassi</t></si>
                    </sst>
                    """);
            }

            var sheetEntry = archive.CreateEntry("xl/worksheets/sheet1.xml");
            using (var writer = new StreamWriter(sheetEntry.Open(), Encoding.UTF8))
            {
                writer.Write(
                    """
                    <?xml version="1.0" encoding="UTF-8"?>
                    <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                      <sheetData>
                        <row r="1">
                          <c r="A1" t="s"><v>0</v></c>
                          <c r="B1" t="s"><v>1</v></c>
                          <c r="C1" t="s"><v>2</v></c>
                        </row>
                        <row r="2">
                          <c r="A2" t="s"><v>3</v></c>
                          <c r="B2" t="s"><v>4</v></c>
                          <c r="C2"><v>120.00</v></c>
                        </row>
                      </sheetData>
                    </worksheet>
                    """);
            }
        }

        return ms.ToArray();
    }

    private sealed class DummyHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }
}
