namespace PriceWise.Domain.Entities;

public abstract class AuditedEntity
{
    public int Id { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedOn { get; set; }
    public bool IsDeleted { get; set; }
}

public class Category : AuditedEntity
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int? ParentCategoryId { get; set; }
    public Category? ParentCategory { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Comma-separated key specifications that decide whether two products are the same variant (SRS 4.7).</summary>
    public string CriticalSpecs { get; set; } = "";
    public ICollection<Product> Products { get; set; } = new List<Product>();
}

public class Product : AuditedEntity
{
    public string Name { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    /// <summary>Normalised key/value specifications as JSON.</summary>
    public string SpecificationsJson { get; set; } = "{}";
    public string? Sku { get; set; }
    public string? Mpn { get; set; }
    public string? Gtin { get; set; }
    public bool IsFeatured { get; set; }
    public ItemCondition Condition { get; set; } = ItemCondition.New;
    public ICollection<MarketplaceListing> Listings { get; set; } = new List<MarketplaceListing>();
}

/// <summary>One marketplace offer in the normalised schema (SRS 3.2.5).</summary>
public class MarketplaceListing
{
    public long Id { get; set; }
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    public Marketplace Marketplace { get; set; }
    public string? ExternalProductId { get; set; }
    public string Title { get; set; } = "";
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string? Sku { get; set; }
    public string? Seller { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "INR";
    public decimal? GstRatePct { get; set; }
    public bool? PriceIncludesGst { get; set; }
    public decimal? ShippingCost { get; set; }
    public Availability Availability { get; set; } = Availability.Unknown;
    public string? Warranty { get; set; }
    public string? DeliveryEstimate { get; set; }
    public string? ProductUrl { get; set; }
    public string? SourceUrl { get; set; }
    public string SpecificationsJson { get; set; } = "{}";
    public ListingSource SourceType { get; set; } = ListingSource.Manual;
    public Verification VerificationStatus { get; set; } = Verification.Unverified;
    public ItemCondition Condition { get; set; } = ItemCondition.Unknown;
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
}

public class ProductMatch
{
    public long Id { get; set; }
    public long ListingId { get; set; }
    public MarketplaceListing? Listing { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Confidence { get; set; }
    public string MatchedSpecsJson { get; set; } = "[]";
    public string DifferingSpecsJson { get; set; } = "[]";
    public string UnverifiedSpecsJson { get; set; } = "[]";
    public string GatesJson { get; set; } = "[]";
    public MatchStatus Status { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedOn { get; set; }
    public string? ReviewReason { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}

public class PriceHistory
{
    public long Id { get; set; }
    public long ListingId { get; set; }
    public MarketplaceListing? Listing { get; set; }
    public int? ProductId { get; set; }
    public Marketplace Marketplace { get; set; }
    public decimal Price { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public ListingSource SourceType { get; set; }
}
