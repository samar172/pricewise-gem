using PriceWise.Application.Matching;
using PriceWise.Domain;

namespace PriceWise.UnitTests;

public class NormaliserTests
{
    [Theory]
    [InlineData("16 GB", "16gb")]
    [InlineData("16GB", "16gb")]
    [InlineData("16 gb", "16gb")]
    [InlineData("1 TB", "1024gb")]
    [InlineData("1TB", "1024gb")]
    [InlineData("512 GB SSD", "512gbssd")]
    [InlineData("15.6\"", "15.6in")]
    [InlineData("15.6 inch", "15.6in")]
    [InlineData("15.6 in", "15.6in")]
    [InlineData("Core i5-1235U", "corei51235u")]
    public void Spec_values_are_normalised(string raw, string expected) => Assert.Equal(expected, Normaliser.SpecValue(raw));

    [Fact]
    public void Titles_drop_marketing_words_and_unify_units()
    {
        var t = Normaliser.Title("NEW Latest ExampleBook 15 Laptop (16GB / 1 TB SSD) 15.6\" with Free Bag");
        Assert.DoesNotContain("new", t.Split(' ')); Assert.DoesNotContain("free", t.Split(' '));
        Assert.Contains("16gb", t); Assert.Contains("1024gb", t); Assert.Contains("15.6in", t);
    }

    [Theory]
    [InlineData("EB15-I5-16-512", "eb15i516512")]
    [InlineData(" eb15 i5 16 512 ", "eb15i516512")]
    [InlineData(null, "")]
    public void Models_ignore_case_spaces_and_hyphens(string? raw, string expected) => Assert.Equal(expected, Normaliser.Model(raw));

    [Theory]
    [InlineData("HP", "Hewlett-Packard", true)]
    [InlineData("Nimbus", "nimbus", true)]
    [InlineData("Nimbus", "Aurora", false)]
    public void Brand_aliases_are_mapped(string a, string b, bool same) => Assert.Equal(same, Normaliser.Brand(a) == Normaliser.Brand(b));
}

public class TextSimilarityTests
{
    [Fact] public void Identical_strings_score_100() { Assert.Equal(100, TextSimilarity.JaroWinkler("abc", "abc")); Assert.Equal(100, TextSimilarity.TokenSetRatio("a b", "b a")); }
    [Fact] public void Disjoint_strings_score_low() => Assert.True(TextSimilarity.TitleSimilarity("laptop", "chair") < 50);
    [Fact] public void Token_set_ignores_order_and_extra_words() => Assert.True(TextSimilarity.TokenSetRatio("examplebook 15 i5 16gb", "16gb i5 examplebook 15 backpack") > 85);
    [Fact] public void Levenshtein_distance_is_correct() { Assert.Equal(3, TextSimilarity.Levenshtein("kitten", "sitting")); Assert.Equal(0, TextSimilarity.Levenshtein("", "")); Assert.Equal(4, TextSimilarity.Levenshtein("", "abcd")); }
    [Fact] public void Scores_stay_between_0_and_100()
    {
        foreach (var (a, b) in new[] { ("", ""), ("a", ""), ("laptop 16gb", "laptop 8gb"), ("xyz", "abc") })
        {
            var t = TextSimilarity.TitleSimilarity(a, b);
            Assert.InRange(t, 0, 100.0001);
        }
    }
}

public class MatchingEngineTests
{
    private static readonly string[] Critical = ["processor", "ram", "storage", "screen"];
    private readonly MatchingEngine _engine = new();

    private static ItemProfile P(string? brand = "ExampleBook", string? model = "EB15-I5-16-512", string title = "ExampleBook 15 Laptop Intel Core i5 16GB 512GB SSD 15.6 inch",
        string? sku = null, ItemCondition cond = ItemCondition.New, params (string, string)[] specs) =>
        new(brand, model, title, sku, null, null, (specs.Length > 0 ? specs : DefaultSpecs).ToDictionary(x => x.Item1, x => x.Item2), cond);

    private static readonly (string, string)[] DefaultSpecs = [("processor", "i5-1235U"), ("ram", "16 GB"), ("storage", "512 GB"), ("screen", "15.6 inch"), ("warranty", "3 years")];

    [Fact]
    public void Same_model_and_specs_is_auto_approved_with_high_confidence()
    {
        var listing = P(title: "ExampleBook EB15-I5-16-512 15.6\" Laptop (i5-1235U/16 GB/512 GB SSD)", specs: [("processor", "i5-1235u"), ("ram", "16GB"), ("storage", "512gb"), ("screen", "15.6\""), ("warranty", "1 year")]);
        var r = _engine.Evaluate(P(), listing, Critical);
        Assert.Equal(MatchStatus.AutoApproved, r.Status);
        Assert.True(r.Confidence >= 90, $"confidence {r.Confidence}");
        Assert.Equal(100m, r.ModelScore); Assert.Equal(100m, r.BrandScore); Assert.Equal(100m, r.SpecScore);
        Assert.Equal(4, r.Matched.Count(x => x.Critical));
        Assert.Contains(r.Differing, x => x.Key == "warranty" && !x.Critical);   // warranty differs but is not critical
        Assert.Empty(r.Gates);
    }

    [Fact]
    public void Confidence_formula_is_the_weighted_sum()
    {
        var r = _engine.Evaluate(P(), P(), Critical);   // both carry a model, so all four components count
        var expected = Math.Round(0.35m * r.ModelScore + 0.15m * r.BrandScore + 0.20m * r.TitleScore + 0.30m * r.SpecScore, 1);
        Assert.Equal(expected, r.Confidence);
    }

    [Fact]
    public void Different_ram_is_capped_at_60_and_never_auto_approved()   // TC-13
    {
        var listing = P(model: "EB15-I5-16-512", specs: [("processor", "i5-1235U"), ("ram", "8 GB"), ("storage", "512 GB"), ("screen", "15.6 inch")]);
        var r = _engine.Evaluate(P(), listing, Critical);
        Assert.Equal(MatchStatus.Suggested, r.Status);
        Assert.True(r.Confidence <= 60);
        Assert.Contains(r.Gates, g => g.StartsWith("G3"));
        Assert.Contains(r.Differing, x => x.Key == "ram" && x.Critical);
    }

    [Fact]
    public void Similar_title_but_different_model_is_rejected_by_gate_G2()   // TC-14
    {
        var listing = P(model: "EB15-I5-8-512", title: "ExampleBook 15 Laptop Intel Core i5 16GB 512GB SSD 15.6 inch");
        var r = _engine.Evaluate(P(), listing, Critical);
        Assert.Null(r.Status);
        Assert.True(r.Confidence <= 40);
        Assert.Contains(r.Gates, g => g.StartsWith("G2"));
        Assert.True(r.TitleScore > 90, "the titles really are near-identical");
    }

    [Fact]
    public void Different_brands_are_rejected_by_gate_G1()
    {
        var r = _engine.Evaluate(P(), P(brand: "OtherBrand"), Critical);
        Assert.Null(r.Status); Assert.True(r.Confidence <= 30); Assert.Contains(r.Gates, g => g.StartsWith("G1"));
    }

    [Fact]
    public void Title_similarity_alone_never_auto_approves()
    {
        // No model, no identifiers, no comparable specifications: only title and brand can score.
        var title = "ExampleBook 15 Laptop Intel Core i5 16GB 512GB SSD 15.6 inch";
        var empty = new Dictionary<string, string>();
        var product = new ItemProfile("ExampleBook", null, title, null, null, null, empty, ItemCondition.New);
        var listing = new ItemProfile("ExampleBook", null, title, null, null, null, empty, ItemCondition.New);
        var r = _engine.Evaluate(product, listing, Critical);
        Assert.NotEqual(MatchStatus.AutoApproved, r.Status);
    }

    [Fact]
    public void Brand_plus_three_equal_critical_specs_can_approve_without_a_model()
    {
        var product = P(model: null);
        var listing = P(model: null, title: "ExampleBook 15 Laptop Intel Core i5 16GB 512GB SSD 15.6 inch");
        var r = _engine.Evaluate(product, listing, Critical);
        Assert.Equal(MatchStatus.AutoApproved, r.Status);
    }

    [Fact]
    public void A_critical_spec_known_on_one_side_only_blocks_auto_approval_without_a_model_match()
    {
        var listing = P(model: null, specs: [("ram", "16 GB"), ("storage", "512 GB"), ("screen", "15.6 inch")]);       // processor missing
        var product = P(model: null);
        var r = _engine.Evaluate(product, listing, Critical);
        Assert.Single(r.Unverified, x => x.Key == "processor");
        Assert.NotEqual(MatchStatus.AutoApproved, r.Status);
        Assert.Contains(r.Gates, g => g.StartsWith("G4"));
    }

    [Fact]
    public void An_exact_model_match_still_approves_with_an_unverified_spec_but_warns()
    {
        var listing = P(specs: [("ram", "16 GB"), ("storage", "512 GB"), ("screen", "15.6 inch")]);
        var r = _engine.Evaluate(P(), listing, Critical);
        Assert.Equal(MatchStatus.AutoApproved, r.Status);
        Assert.Contains(r.Unverified, x => x.Key == "processor"); Assert.Contains(r.Gates, g => g.StartsWith("G4"));
    }

    [Fact]
    public void Different_condition_is_treated_as_a_critical_difference()
    {
        var r = _engine.Evaluate(P(), P(cond: ItemCondition.Refurbished), Critical);
        Assert.NotEqual(MatchStatus.AutoApproved, r.Status);
        Assert.Contains(r.Gates, g => g.Contains("condition"));
    }

    [Fact]
    public void A_shared_sku_counts_as_an_exact_identifier()
    {
        var r = _engine.Evaluate(P(model: null, sku: "SKU-123"), P(model: null, sku: "sku123"), Critical);
        Assert.Equal(100m, r.ModelScore);
    }

    [Fact]
    public void Without_a_comparable_model_the_other_weights_are_renormalised()
    {
        var r = _engine.Evaluate(P(model: null), P(model: null), Critical);
        var expected = Math.Round((0.15m * r.BrandScore + 0.20m * r.TitleScore + 0.30m * r.SpecScore) / 0.65m, 1);
        Assert.Equal(expected, r.Confidence);
        Assert.Equal(0m, r.ModelScore);
    }

    [Fact]
    public void Weights_must_sum_to_one() { Assert.True(new MatchSettings().WeightsAreValid()); Assert.False((new MatchSettings { WTitle = 0.5m }).WeightsAreValid()); }

    [Fact]
    public void Threshold_is_configurable()
    {
        var strict = new MatchingEngine(new MatchSettings { AutoApproveThreshold = 100m });
        Assert.Equal(MatchStatus.Suggested, strict.Evaluate(P(), P(title: "ExampleBook 15 something different"), Critical).Status);
    }
}
