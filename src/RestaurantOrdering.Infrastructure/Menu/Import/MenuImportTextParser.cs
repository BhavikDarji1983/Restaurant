using System.Globalization;
using System.Text.RegularExpressions;
using RestaurantOrdering.Application.Features.Menu;

namespace RestaurantOrdering.Infrastructure.Menu.Import;

public static partial class MenuImportTextParser
{
    public static decimal? TryParsePrice(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var cleaned = raw.Trim();
        // Strip common currency symbols and prefixes (e.g. $, ₹, Rs., INR, USD, €).
        cleaned = CurrencyPrefixRegex().Replace(cleaned, string.Empty).Trim();
        cleaned = cleaned.Replace(",", string.Empty).Replace(" ", string.Empty);

        if (decimal.TryParse(cleaned, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
        {
            return decimal.Round(parsed, 2, MidpointRounding.AwayFromZero);
        }

        return null;
    }

    public static bool TryParseBool(string? raw, bool defaultValue = false)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }

        var normalized = raw.Trim().ToLowerInvariant();
        return normalized switch
        {
            "true" or "yes" or "y" or "1" or "veg" or "vegetarian" or "vegan" or "available" or "in stock" or "active" => true,
            "false" or "no" or "n" or "0" or "non-veg" or "nonveg" or "unavailable" or "sold out" or "out of stock" or "inactive" => false,
            _ => defaultValue
        };
    }

    public static string? NormalizeNullable(string? raw, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }

    public static MenuImportRowDto BuildValidatedRow(
        int rowNumber,
        string? categoryName,
        string? itemName,
        string? description,
        decimal? price,
        string? sku,
        bool isVegetarian,
        bool isVegan,
        bool isGlutenFree,
        bool isSpicy,
        string? allergenInfo,
        bool isAvailable)
    {
        var errors = new List<string>();
        var safeCategory = (categoryName ?? string.Empty).Trim();
        var safeName = (itemName ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(safeCategory))
        {
            safeCategory = "General";
        }
        else if (safeCategory.Length > 120)
        {
            errors.Add("Category name exceeds 120 characters.");
        }

        if (string.IsNullOrWhiteSpace(safeName))
        {
            errors.Add("Item name is required.");
        }
        else if (safeName.Length > 160)
        {
            errors.Add("Item name exceeds 160 characters.");
        }

        if (!price.HasValue)
        {
            errors.Add("Price is missing or invalid.");
        }
        else if (price.Value < 0m)
        {
            errors.Add("Price cannot be negative.");
        }

        return new MenuImportRowDto(
            rowNumber,
            safeCategory,
            safeName,
            NormalizeNullable(description, 1000),
            price,
            NormalizeNullable(sku, 64)?.ToUpperInvariant(),
            isVegetarian,
            isVegan,
            isGlutenFree,
            isSpicy,
            NormalizeNullable(allergenInfo, 500),
            isAvailable,
            errors);
    }

    public static IReadOnlyList<MenuImportRowDto> ParseTabularRows(
        IReadOnlyList<IReadOnlyList<string>> tableRows,
        int maxRows,
        List<string> warnings)
    {
        if (tableRows.Count == 0)
        {
            warnings.Add("No rows were found in the uploaded file.");
            return [];
        }

        var headerIndexMap = BuildHeaderMap(tableRows[0]);
        var hasHeader = headerIndexMap.Count >= 2;
        var startIndex = hasHeader ? 1 : 0;

        if (!hasHeader)
        {
            warnings.Add("Header row was not recognized; assuming columns: Category, Item Name, Price, Description.");
            headerIndexMap["category"] = 0;
            headerIndexMap["name"] = 1;
            headerIndexMap["price"] = 2;
            headerIndexMap["description"] = 3;
        }

        var rows = new List<MenuImportRowDto>();
        for (var i = startIndex; i < tableRows.Count; i++)
        {
            if (rows.Count >= maxRows)
            {
                warnings.Add($"Only the first {maxRows} rows were loaded into the preview.");
                break;
            }

            var rawRow = tableRows[i];
            if (rawRow.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            string? Get(string key) =>
                headerIndexMap.TryGetValue(key, out var idx) && idx < rawRow.Count ? rawRow[idx] : null;

            var category = Get("category");
            var name = Get("name");
            var description = Get("description");
            var price = TryParsePrice(Get("price"));
            var sku = Get("sku");
            var isVeg = TryParseBool(Get("vegetarian"), false);
            var isVegan = TryParseBool(Get("vegan"), false);
            var isGf = TryParseBool(Get("glutenfree"), false);
            var isSpicy = TryParseBool(Get("spicy"), false);
            var allergens = Get("allergens");
            var isAvailable = TryParseBool(Get("available"), true);

            rows.Add(BuildValidatedRow(
                i + 1,
                category,
                name,
                description,
                price,
                sku,
                isVeg,
                isVegan,
                isGf,
                isSpicy,
                allergens,
                isAvailable));
        }

        return rows;
    }

    public static IReadOnlyList<MenuImportRowDto> ParseUnstructuredText(
        string text,
        int maxRows,
        List<string> warnings)
    {
        var lines = text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => WhitespaceRegex().Replace(l, " ").Trim())
            .Where(l => l.Length > 0)
            .ToList();

        var rows = new List<MenuImportRowDto>();
        var currentCategory = "General";

        for (var i = 0; i < lines.Count; i++)
        {
            if (rows.Count >= maxRows)
            {
                warnings.Add($"Only the first {maxRows} extracted items were loaded into the preview.");
                break;
            }

            var line = lines[i];
            var match = PriceLineRegex().Match(line);
            if (match.Success)
            {
                var itemName = match.Groups["name"].Value.Trim(' ', '-', '•', '·', '.', ':');
                var price = TryParsePrice(match.Groups["price"].Value);
                if (string.IsNullOrWhiteSpace(itemName))
                {
                    continue;
                }

                string? description = null;
                if (i + 1 < lines.Count && !PriceLineRegex().IsMatch(lines[i + 1]) && !LooksLikeCategoryHeader(lines[i + 1]))
                {
                    description = lines[i + 1];
                    i++;
                }

                var lower = $"{itemName} {description}".ToLowerInvariant();
                rows.Add(BuildValidatedRow(
                    rows.Count + 1,
                    currentCategory,
                    itemName,
                    description,
                    price,
                    sku: null,
                    isVegetarian: lower.Contains("(v)") || lower.Contains("[v]") || lower.Contains("veg"),
                    isVegan: lower.Contains("vegan"),
                    isGlutenFree: lower.Contains("gluten free") || lower.Contains("gluten-free") || lower.Contains("(gf)"),
                    isSpicy: lower.Contains("spicy") || lower.Contains("hot"),
                    allergenInfo: null,
                    isAvailable: !lower.Contains("sold out") && !lower.Contains("unavailable")));
            }
            else if (LooksLikeCategoryHeader(line))
            {
                currentCategory = line.Trim(' ', ':', '-', '•', '=');
            }
        }

        return rows;
    }

    private static bool LooksLikeCategoryHeader(string line)
    {
        if (line.Length < 2 || line.Length > 48)
        {
            return false;
        }

        if (line.EndsWith(':') || line.All(c => !char.IsLetter(c) || char.IsUpper(c)))
        {
            return true;
        }

        return false;
    }

    private static Dictionary<string, int> BuildHeaderMap(IReadOnlyList<string> headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < headers.Count; i++)
        {
            var normalized = HeaderCleanupRegex().Replace(headers[i].Trim().ToLowerInvariant(), string.Empty);
            if (string.IsNullOrEmpty(normalized))
            {
                continue;
            }

            if (normalized is "category" or "categoryname" or "section" or "group" or "menu")
            {
                map.TryAdd("category", i);
            }
            else if (normalized is "item" or "itemname" or "name" or "dish" or "dishname" or "product" or "title")
            {
                map.TryAdd("name", i);
            }
            else if (normalized is "description" or "desc" or "details" or "notes" or "summary")
            {
                map.TryAdd("description", i);
            }
            else if (normalized is "price" or "baseprice" or "rate" or "amount" or "cost" or "mrp")
            {
                map.TryAdd("price", i);
            }
            else if (normalized is "sku" or "code" or "itemcode")
            {
                map.TryAdd("sku", i);
            }
            else if (normalized is "veg" or "vegetarian" or "isveg" or "isvegetarian")
            {
                map.TryAdd("vegetarian", i);
            }
            else if (normalized is "vegan" or "isvegan")
            {
                map.TryAdd("vegan", i);
            }
            else if (normalized is "gf" or "glutenfree" or "isglutenfree")
            {
                map.TryAdd("glutenfree", i);
            }
            else if (normalized is "spicy" or "isspicy" or "hot")
            {
                map.TryAdd("spicy", i);
            }
            else if (normalized is "allergen" or "allergens" or "allergeninfo")
            {
                map.TryAdd("allergens", i);
            }
            else if (normalized is "available" or "isavailable" or "availability" or "status" or "instock")
            {
                map.TryAdd("available", i);
            }
        }

        return map;
    }

    [GeneratedRegex(@"^(?:rs\.?|inr|usd|eur|gbp|\$|₹|€|£)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex CurrencyPrefixRegex();

    [GeneratedRegex(@"[^a-z0-9]")]
    private static partial Regex HeaderCleanupRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^(?<name>.+?)\s+(?:rs\.?|inr|usd|eur|gbp|\$|₹|€|£)?\s*(?<price>\d{1,5}(?:[.,]\d{1,2})?)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex PriceLineRegex();
}
