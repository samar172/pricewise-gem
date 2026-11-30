namespace PriceWise.Domain;

public enum Marketplace { Gem, AmazonIn, Flipkart, Other }
public enum Availability { InStock, LimitedStock, OutOfStock, Unknown }
public enum ListingSource { Sample, Csv, Json, Api, Manual }
public enum Verification { Unverified, Verified, Rejected }
public enum ItemCondition { New, Refurbished, Used, Unknown }
public enum MatchStatus { AutoApproved, Suggested, Approved, Rejected }
public enum IntegrationType { Api, Feed, Csv, Json, Manual, Sample }
public enum SourceStatus { Disabled, Active, Degraded }
public enum ImportStatus { Completed, Partial, Failed }
public enum NotificationType { PriceAlert, System, Import }
public enum Freshness { Fresh, Aging, Stale }

public static class Roles
{
    public const string Administrator = "Administrator";
    public const string RegisteredUser = "RegisteredUser";
    public static readonly string[] All = [Administrator, RegisteredUser];
}

public static class MarketplaceNames
{
    public static string Display(Marketplace m) => m switch
    {
        Marketplace.Gem => "GeM",
        Marketplace.AmazonIn => "Amazon India",
        Marketplace.Flipkart => "Flipkart",
        _ => "Other",
    };
}
