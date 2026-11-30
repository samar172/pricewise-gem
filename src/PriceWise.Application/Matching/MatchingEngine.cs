using PriceWise.Domain;

namespace PriceWise.Application.Matching;

public sealed record MatchSettings
{
    public decimal WModel { get; init; } = 0.35m;
    public decimal WBrand { get; init; } = 0.15m;
    public decimal WTitle { get; init; } = 0.20m;
    public decimal WSpecs { get; init; } = 0.30m;
    public decimal AutoApproveThreshold { get; init; } = 85m;
    public decimal SuggestFrom { get; init; } = 60m;

    public bool WeightsAreValid() => WModel + WBrand + WTitle + WSpecs == 1.00m && WModel >= 0 && WBrand >= 0 && WTitle >= 0 && WSpecs >= 0;
}

/// <summary>What the engine knows about a product or a listing.</summary>
public sealed record ItemProfile(
    string? Brand, string? Model, string? Title, string? Sku, string? Mpn, string? Gtin,
    IReadOnlyDictionary<string, string> Specs, ItemCondition Condition);

public sealed record SpecItem(string Key, string? ProductValue, string? ListingValue, bool Critical);

public sealed record MatchResult(
    decimal Confidence, MatchStatus? Status,
    decimal ModelScore, decimal BrandScore, decimal TitleScore, decimal SpecScore,
    IReadOnlyList<SpecItem> Matched, IReadOnlyList<SpecItem> Differing, IReadOnlyList<SpecItem> Unverified,
    IReadOnlyList<string> Gates)
{
    /// <summary>True when the pair may be shown to an administrator (not rejected outright).</summary>
    public bool IsCandidate => Status is MatchStatus.AutoApproved or MatchStatus.Suggested;
}

/// <summary>
/// Strict product matching (SRS 4.7). Confidence = wM*M + wB*B + wT*T + wS*S, then gating rules cap it, then the decision rules apply.
/// Title similarity alone can never approve a match: it carries 20% of the score and auto-approval needs an exact identifier
/// or equal critical specifications.
/// </summary>
public sealed class MatchingEngine(MatchSettings? settings = null)
{
    private readonly MatchSettings _s = settings ?? new MatchSettings();

    public MatchResult Evaluate(ItemProfile product, ItemProfile listing, IReadOnlyCollection<string> criticalKeys)
    {
        var critical = criticalKeys.Select(Normaliser.SpecKey).ToHashSet();

        // --- hard identifiers
        var pm = Normaliser.Model(product.Model); var lm = Normaliser.Model(listing.Model);
        var bothModels = pm.Length > 0 && lm.Length > 0;
        var modelEqual = bothModels && pm == lm;
        var idEqual = SameId(product.Sku, listing.Sku) || SameId(product.Mpn, listing.Mpn) || SameId(product.Gtin, listing.Gtin);
        var idComparable = SameKind(product.Sku, listing.Sku) || SameKind(product.Mpn, listing.Mpn) || SameKind(product.Gtin, listing.Gtin);
        // Model/identifier evidence is only available when both sides carry one. Otherwise it is left out and the other weights are re-normalised,
        // so that an item with no model number can still be matched on brand and critical specifications (and never on its title alone).
        var mAvailable = bothModels || idComparable;
        var m = modelEqual || idEqual ? 100m : 0m;

        // --- brand
        var pb = Normaliser.Brand(product.Brand); var lb = Normaliser.Brand(listing.Brand);
        var bothBrands = pb.Length > 0 && lb.Length > 0;
        var b = bothBrands && pb == lb ? 100m : 0m;

        // --- title
        var t = (decimal)TextSimilarity.TitleSimilarity(Normaliser.Title(product.Title), Normaliser.Title(listing.Title));

        // --- specifications
        var (matched, differing, unverified) = CompareSpecs(product, listing, critical);
        var matchedCritical = matched.Count(x => x.Critical);
        var differingCritical = differing.Count(x => x.Critical);
        var unverifiedCritical = unverified.Count(x => x.Critical);
        var comparable = matchedCritical + differingCritical;
        var s = comparable == 0 ? 50m : 100m * matchedCritical / comparable;

        var wM = mAvailable ? _s.WModel : 0m;
        var totalWeight = wM + _s.WBrand + _s.WTitle + _s.WSpecs;
        var confidence = (wM * m + _s.WBrand * b + _s.WTitle * t + _s.WSpecs * s) / totalWeight;

        // --- gating rules, applied in order
        var gates = new List<string>();
        var rejected = false;
        if (bothBrands && pb != lb) { confidence = Math.Min(confidence, 30m); gates.Add("G1: brands differ"); rejected = true; }
        if (bothModels && !modelEqual && !idEqual) { confidence = Math.Min(confidence, 40m); gates.Add("G2: model numbers differ"); rejected = true; }
        var conditionDiffers = product.Condition != ItemCondition.Unknown && listing.Condition != ItemCondition.Unknown && product.Condition != listing.Condition;
        if (differingCritical > 0 || conditionDiffers)
        {
            confidence = Math.Min(confidence, 60m);
            gates.Add(conditionDiffers ? "G3: condition differs (new / refurbished / used)" : "G3: a critical specification differs (different variant)");
        }
        var hasG3 = gates.Any(g => g.StartsWith("G3"));
        if (unverifiedCritical > 0) gates.Add($"G4: {unverifiedCritical} critical specification(s) known on one side only");

        confidence = Math.Round(Math.Clamp(confidence, 0m, 100m), 1, MidpointRounding.AwayFromZero);

        // --- decision
        MatchStatus? status;
        if (rejected || confidence < _s.SuggestFrom) status = null; // not a candidate
        else
        {
            var evidence = m == 100m || (b == 100m && comparable >= 3 && differingCritical == 0);
            var g4Blocks = unverifiedCritical > 0 && m != 100m;
            status = confidence >= _s.AutoApproveThreshold && !hasG3 && evidence && !g4Blocks
                ? MatchStatus.AutoApproved
                : MatchStatus.Suggested;
        }
        return new MatchResult(confidence, status, m, b, Math.Round(t, 1), Math.Round(s, 1), matched, differing, unverified, gates);
    }

    private static bool SameKind(string? a, string? b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b);

    private static bool SameId(string? a, string? b) =>
        !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && Normaliser.Identifier(a) == Normaliser.Identifier(b);

    private static (List<SpecItem> Matched, List<SpecItem> Differing, List<SpecItem> Unverified) CompareSpecs(ItemProfile p, ItemProfile l, HashSet<string> critical)
    {
        var ps = p.Specs.GroupBy(kv => Normaliser.SpecKey(kv.Key)).ToDictionary(g => g.Key, g => g.First());
        var ls = l.Specs.GroupBy(kv => Normaliser.SpecKey(kv.Key)).ToDictionary(g => g.Key, g => g.First());
        var matched = new List<SpecItem>(); var differing = new List<SpecItem>(); var unverified = new List<SpecItem>();
        foreach (var key in ps.Keys.Union(ls.Keys).OrderBy(k => !critical.Contains(k)).ThenBy(k => k))
        {
            var has = (ps.TryGetValue(key, out var pv), ls.TryGetValue(key, out var lv));
            var label = (pv.Key ?? lv.Key) ?? key;
            var isCritical = critical.Contains(key);
            if (has.Item1 && has.Item2)
            {
                var item = new SpecItem(label, pv.Value, lv.Value, isCritical);
                if (Normaliser.SpecValue(pv.Value) == Normaliser.SpecValue(lv.Value)) matched.Add(item); else differing.Add(item);
            }
            else unverified.Add(new SpecItem(label, has.Item1 ? pv.Value : null, has.Item2 ? lv.Value : null, isCritical));
        }
        return (matched, differing, unverified);
    }
}
