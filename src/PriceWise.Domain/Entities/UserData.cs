namespace PriceWise.Domain.Entities;

public class Wishlist
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}

public class SavedComparison
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int Quantity { get; set; } = 1;
    public string ResultsJson { get; set; } = "{}";
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}

public class PriceAlert
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal TargetPrice { get; set; }
    public Marketplace? Marketplace { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? LastTriggeredAt { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}

public class Notification
{
    public long Id { get; set; }
    public string UserId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public NotificationType Type { get; set; }
    public string? Url { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}

public class ComparisonHistory
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public DateTime ComparisonDate { get; set; } = DateTime.UtcNow;
    public string ResultsJson { get; set; } = "{}";
}

public class SearchHistory
{
    public long Id { get; set; }
    public string UserId { get; set; } = "";
    public string QueryText { get; set; } = "";
    public DateTime SearchedOn { get; set; } = DateTime.UtcNow;
}
