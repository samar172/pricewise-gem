using PriceWise.Application.Pricing;
using PriceWise.Domain;

namespace PriceWise.UnitTests;

public class PriceAnalyzerTests
{
    private static readonly DateTime Now = new(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc);

    // Worked example of the report (Appendix A.3): ExampleBook 15, illustrative figures.
    private static List<ListingPrice> Example() =>
    [
        new(1, Marketplace.Gem, 48500m, 18m, false, 0m, Availability.InStock, ItemCondition.New, Now),
        new(2, Marketplace.AmazonIn, 55990m, 18m, true, 0m, Availability.InStock, ItemCondition.New, Now),
        new(3, Marketplace.Flipkart, 54499m, 18m, true, 99m, Availability.InStock, ItemCondition.New, Now),
        new(4, Marketplace.Other, 56200m, 18m, true, 0m, Availability.InStock, ItemCondition.New, Now),
    ];

    [Fact]
    public void Final_prices_follow_the_formula()
    {
        var a = PriceAnalyzer.Analyse(Example(), Now);
        Assert.Equal(57230.00m, a.Listings.Single(l => l.Marketplace == Marketplace.Gem).FinalPrice);       // 48,500 x 1.18
        Assert.Equal(55990.00m, a.Listings.Single(l => l.Marketplace == Marketplace.AmazonIn).FinalPrice);
        Assert.Equal(54598.00m, a.Listings.Single(l => l.Marketplace == Marketplace.Flipkart).FinalPrice);  // + 99 shipping
        Assert.Equal(56200.00m, a.Listings.Single(l => l.Marketplace == Marketplace.Other).FinalPrice);
    }

    [Fact]
    public void Statistics_match_the_report()   // TC-16
    {
        var s = PriceAnalyzer.Analyse(Example(), Now).Statistics!;
        Assert.Equal(54598.00m, s.Min); Assert.Equal(57230.00m, s.Max);
        Assert.Equal(56004.50m, s.Average); Assert.Equal(56095.00m, s.Median);
        Assert.Equal(2632.00m, s.Spread);
        Assert.Equal(Marketplace.Flipkart, s.CheapestMarketplace); Assert.Equal(Marketplace.Gem, s.DearestMarketplace);
    }

    [Fact]
    public void Indicative_savings_match_the_report()   // TC-17
    {
        var sv = PriceAnalyzer.Analyse(Example(), Now).Savings!;
        Assert.Equal(2632.00m, sv.Amount); Assert.Equal(4.6m, sv.Percent); Assert.False(sv.GemIsLowest);
        Assert.Equal(Marketplace.Flipkart, sv.LowestOtherMarketplace);
    }

    [Fact]
    public void Quantity_ten_applies_shipping_once()   // TC-18
    {
        var a = PriceAnalyzer.Analyse(Example(), Now, new AnalysisOptions(Quantity: 10));
        Assert.Equal(572300.00m, a.Listings.Single(l => l.Marketplace == Marketplace.Gem).FinalPrice);
        Assert.Equal(545089.00m, a.Listings.Single(l => l.Marketplace == Marketplace.Flipkart).FinalPrice);   // 54,499 x 10 + 99
        Assert.Equal(27211.00m, a.Savings!.Amount); Assert.Equal(4.8m, a.Savings.Percent);
    }

    [Fact]
    public void When_GeM_is_cheapest_savings_are_zero_and_flagged()
    {
        var list = Example(); list[0] = list[0] with { Price = 40000m };
        var sv = PriceAnalyzer.Analyse(list, Now).Savings!;
        Assert.True(sv.GemIsLowest); Assert.Equal(0m, sv.Amount); Assert.Equal(0m, sv.Percent);
    }

    [Fact]
    public void Without_a_GeM_listing_there_is_a_range_but_no_savings()
    {
        var a = PriceAnalyzer.Analyse(Example().Where(l => l.Marketplace != Marketplace.Gem), Now);
        Assert.Null(a.Savings); Assert.NotNull(a.Statistics);
    }

    [Fact]
    public void Unknown_tax_basis_is_flagged_and_excluded_unless_the_setting_includes_it()   // TC-11
    {
        var list = Example(); list.Add(new(5, Marketplace.Other, 30000m, null, null, 0m, Availability.InStock, ItemCondition.New, Now));
        var a = PriceAnalyzer.Analyse(list, Now);
        var unknown = a.Listings.Single(l => l.Id == 5);
        Assert.True(unknown.TaxUnknown); Assert.False(unknown.Comparable);
        Assert.Equal(54598.00m, a.Statistics!.Min);   // the suspiciously cheap listing does not distort the figures
        var included = PriceAnalyzer.Analyse(list, Now, new AnalysisOptions(IncludeUnknownTax: true));
        Assert.Equal(30000.00m, included.Statistics!.Min);
    }

    [Fact]
    public void Exclusive_price_with_an_unknown_rate_is_tax_unknown()
    {
        var a = PriceAnalyzer.Analyse([new(1, Marketplace.Gem, 100m, null, false, 0m, Availability.InStock, ItemCondition.New, Now)], Now);
        Assert.True(a.Listings[0].TaxUnknown);
    }

    [Fact]
    public void Out_of_stock_and_wrong_condition_are_shown_but_excluded_from_statistics()
    {
        var list = Example();
        list.Add(new(6, Marketplace.Other, 10m, 18m, true, 0m, Availability.OutOfStock, ItemCondition.New, Now));
        list.Add(new(7, Marketplace.Other, 20m, 18m, true, 0m, Availability.InStock, ItemCondition.Refurbished, Now));
        var a = PriceAnalyzer.Analyse(list, Now);
        Assert.Equal(6, a.Listings.Count); Assert.Equal(4, a.ComparableCount);
        Assert.True(a.Listings.Single(l => l.Id == 6).OutOfStock); Assert.True(a.Listings.Single(l => l.Id == 7).ConditionMismatch);
        Assert.Equal(54598.00m, a.Statistics!.Min);
    }

    [Fact]
    public void Ranking_is_ascending_by_final_price_with_non_comparable_last()
    {
        var a = PriceAnalyzer.Analyse(Example(), Now);
        Assert.Equal(new[] { Marketplace.Flipkart, Marketplace.AmazonIn, Marketplace.Other, Marketplace.Gem }, a.Listings.OrderBy(l => l.Rank).Select(l => l.Marketplace));
    }

    [Fact]
    public void Missing_shipping_is_treated_as_zero_and_flagged()
    {
        var a = PriceAnalyzer.Analyse([new(1, Marketplace.Gem, 100m, 0m, true, null, Availability.InStock, ItemCondition.New, Now)], Now);
        Assert.Equal(100m, a.Listings[0].FinalPrice); Assert.True(a.Listings[0].ShippingUnknown);
    }

    [Fact] public void Empty_input_gives_no_statistics() { var a = PriceAnalyzer.Analyse([], Now); Assert.Null(a.Statistics); Assert.Null(a.Savings); Assert.Equal(0, a.ComparableCount); }

    [Theory]
    [InlineData(2, Freshness.Fresh)]
    [InlineData(7, Freshness.Fresh)]
    [InlineData(8, Freshness.Aging)]
    [InlineData(30, Freshness.Aging)]
    [InlineData(31, Freshness.Stale)]
    public void Freshness_thresholds(int daysOld, Freshness expected) => Assert.Equal(expected, PriceAnalyzer.Classify(Now.AddDays(-daysOld), Now, 30));

    [Fact]
    public void Even_count_median_averages_the_middle_two()
    {
        var a = PriceAnalyzer.Analyse([.. Example().Take(2)], Now);   // 57,230 and 55,990
        Assert.Equal(56610.00m, a.Statistics!.Median);
    }

    [Fact] public void Quantity_is_clamped() => Assert.Equal(1, PriceAnalyzer.Analyse(Example(), Now, new AnalysisOptions(Quantity: -5)).Quantity);
}
