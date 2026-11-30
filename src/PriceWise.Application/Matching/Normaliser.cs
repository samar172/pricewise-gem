using System.Text;
using System.Text.RegularExpressions;

namespace PriceWise.Application.Matching;

/// <summary>Step 1 of the matching model: make titles, models and specification values comparable.</summary>
public static partial class Normaliser
{
    private static readonly HashSet<string> MarketingWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "new", "latest", "combo", "with", "free", "original", "genuine", "brand", "best", "offer", "sale", "buy", "online", "india", "for", "and", "the", "of",
    };

    private static readonly Dictionary<string, string> BrandAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["hp"] = "hewlettpackard", ["hewlett-packard"] = "hewlettpackard", ["hewlett packard"] = "hewlettpackard",
        ["lg electronics"] = "lg", ["samsung electronics"] = "samsung",
    };

    public static string Brand(string? brand)
    {
        if (string.IsNullOrWhiteSpace(brand)) return "";
        var t = brand.Trim().ToLowerInvariant();
        return BrandAliases.TryGetValue(t, out var a) ? a : NonAlnum().Replace(t, "");
    }

    public static string Model(string? model) => string.IsNullOrWhiteSpace(model) ? "" : NonAlnum().Replace(model.ToLowerInvariant(), "");

    public static string Identifier(string? id) => Model(id);

    public static string Title(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return "";
        var t = title.ToLowerInvariant().Replace("\"", " in ").Replace("″", " in ");
        t = SizeUnits().Replace(t, m => Units(m.Groups[1].Value, m.Groups[2].Value));
        t = InchUnits().Replace(t, m => m.Groups[1].Value + "in");
        t = Punctuation().Replace(t, " ");
        var tokens = t.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(x => !MarketingWords.Contains(x));
        return string.Join(" ", tokens);
    }

    /// <summary>Normalises a specification value so that "16 GB", "16gb" and "16 gb" are one value, 1 TB is 1024 GB and 15.6" is 15.6in.</summary>
    public static string SpecValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var v = value.Trim().ToLowerInvariant().Replace("\"", "in").Replace("″", "in");
        v = SizeUnits().Replace(v, m => Units(m.Groups[1].Value, m.Groups[2].Value));
        v = InchUnits().Replace(v, m => m.Groups[1].Value + "in");
        return Whitespace().Replace(v, "").Replace("-", "").Replace("_", "");
    }

    public static string SpecKey(string key) => key.Trim().ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");

    private static string Units(string number, string unit)
    {
        if (!decimal.TryParse(number, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var n)) return number + unit;
        if (unit.StartsWith("t", StringComparison.OrdinalIgnoreCase)) n *= 1024;
        return n.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "gb";
    }

    [GeneratedRegex("[^a-z0-9]")] private static partial Regex NonAlnum();
    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*(gb|tb)\b")] private static partial Regex SizeUnits();
    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*(?:inch(?:es)?|in)\b")] private static partial Regex InchUnits();
    [GeneratedRegex(@"[^a-z0-9. ]")] private static partial Regex Punctuation();
    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
}
