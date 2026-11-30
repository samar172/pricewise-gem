using PriceWise.Domain;

namespace PriceWise.Application.Pricing;

public sealed record ListingPrice(
    long Id, Marketplace Marketplace, decimal Price, decimal? GstRatePct, bool? PriceIncludesGst, decimal? ShippingCost,
    Availability Availability, ItemCondition Condition, DateTime LastUpdated);

public sealed record AnalysisOptions(int Quantity = 1, bool IncludeUnknownTax = false, int StaleAfterDays = 30, ItemCondition ProductCondition = ItemCondition.New);

public sealed record PricedListing(
    long Id, Marketplace Marketplace, decimal ListedPrice, decimal UnitPriceWithGst, decimal Shipping, decimal FinalPrice,
    bool TaxUnknown, bool ShippingUnknown, bool OutOfStock, bool ConditionMismatch, bool Comparable, Freshness Freshness, int Rank);

public sealed record Savings(decimal GemPrice, decimal LowestOtherPrice, Marketplace LowestOtherMarketplace, decimal Amount, decimal Percent, bool GemIsLowest);

public sealed record PriceStatistics(decimal Min, decimal Max, decimal Average, decimal Median, decimal Spread, Marketplace CheapestMarketplace, Marketplace DearestMarketplace);

public sealed record PriceAnalysis(
    int Quantity, IReadOnlyList<PricedListing> Listings, PriceStatistics? Statistics, Savings? Savings, int ComparableCount);

/// <summary>
/// Price analysis (SRS 4.8). Final payable price F = U x q + S, where U is the unit price including GST and S the shipping per order.
/// Indicative savings = GeM final price minus the lowest final price on another marketplace.
/// </summary>
public static class PriceAnalyzer
{
    public static PriceAnalysis Analyse(IEnumerable<ListingPrice> listings, DateTime nowUtc, AnalysisOptions? options = null)
    {
        var o = options ?? new AnalysisOptions();
        var q = Math.Clamp(o.Quantity, 1, 10_000);

        var priced = listings.Select(l =>
        {
            var taxUnknown = l.PriceIncludesGst is null || (l.PriceIncludesGst == false && l.GstRatePct is null);
            var unit = l.PriceIncludesGst == false && l.GstRatePct is { } g ? l.Price * (1 + g / 100m) : l.Price;
            var shipping = l.ShippingCost ?? 0m;
            var final = Round(unit * q + shipping);
            var outOfStock = l.Availability == Availability.OutOfStock;
            var conditionMismatch = l.Condition != ItemCondition.Unknown && o.ProductCondition != ItemCondition.Unknown && l.Condition != o.ProductCondition;
            var comparable = !outOfStock && !conditionMismatch && (!taxUnknown || o.IncludeUnknownTax);
            return new PricedListing(l.Id, l.Marketplace, l.Price, Round(unit), shipping, final, taxUnknown, l.ShippingCost is null, outOfStock,
                conditionMismatch, comparable, Classify(l.LastUpdated, nowUtc, o.StaleAfterDays), 0);
        }).ToList();

        var ranked = priced.OrderBy(p => p.Comparable ? 0 : 1).ThenBy(p => p.FinalPrice).ThenBy(p => p.Marketplace.ToString()).ToList();
        var rank = 0;
        var withRank = ranked.Select(p => p with { Rank = p.Comparable ? ++rank : 0 }).ToList();

        var comp = withRank.Where(p => p.Comparable).ToList();
        PriceStatistics? stats = null;
        Savings? savings = null;
        if (comp.Count > 0)
        {
            var prices = comp.Select(p => p.FinalPrice).OrderBy(x => x).ToList();
            var median = prices.Count % 2 == 1 ? prices[prices.Count / 2] : Round((prices[prices.Count / 2 - 1] + prices[prices.Count / 2]) / 2m);
            var cheapest = comp.OrderBy(p => p.FinalPrice).ThenBy(p => p.Marketplace.ToString()).First();
            var dearest = comp.OrderByDescending(p => p.FinalPrice).ThenBy(p => p.Marketplace.ToString()).First();
            stats = new PriceStatistics(prices[0], prices[^1], Round(prices.Average()), median, Round(prices[^1] - prices[0]), cheapest.Marketplace, dearest.Marketplace);

            var gem = comp.Where(p => p.Marketplace == Marketplace.Gem).OrderBy(p => p.FinalPrice).FirstOrDefault();
            var other = comp.Where(p => p.Marketplace != Marketplace.Gem).OrderBy(p => p.FinalPrice).FirstOrDefault();
            if (gem is not null && other is not null)
            {
                var gemIsLowest = gem.FinalPrice <= other.FinalPrice;
                var amount = gemIsLowest ? 0m : Round(gem.FinalPrice - other.FinalPrice);
                var pct = gemIsLowest || gem.FinalPrice == 0 ? 0m : Math.Round(amount / gem.FinalPrice * 100m, 1, MidpointRounding.AwayFromZero);
                savings = new Savings(gem.FinalPrice, other.FinalPrice, other.Marketplace, amount, pct, gemIsLowest);
            }
        }
        return new PriceAnalysis(q, withRank, stats, savings, comp.Count);
    }

    public static Freshness Classify(DateTime lastUpdatedUtc, DateTime nowUtc, int staleAfterDays)
    {
        var days = (nowUtc - lastUpdatedUtc).TotalDays;
        return days <= 7 ? Freshness.Fresh : days <= staleAfterDays ? Freshness.Aging : Freshness.Stale;
    }

    private static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
