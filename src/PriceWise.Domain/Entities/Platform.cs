namespace PriceWise.Domain.Entities;

public class DataSource
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public Marketplace Marketplace { get; set; }
    public IntegrationType IntegrationType { get; set; }
    public SourceStatus Status { get; set; } = SourceStatus.Disabled;
    /// <summary>Name of the server-side configuration section holding the feed URL and key. Never the secret itself.</summary>
    public string? ConfigurationReference { get; set; }
    public int? SyncIntervalMinutes { get; set; }
    public DateTime? LastSyncAt { get; set; }
    public string? LastMessage { get; set; }
}

public class DataImportLog
{
    public long Id { get; set; }
    public string? AdminId { get; set; }
    public int? DataSourceId { get; set; }
    public string FileName { get; set; } = "";
    public int ImportedCount { get; set; }
    public int FailedCount { get; set; }
    public ImportStatus Status { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public string? EntityId { get; set; }
    public string? Detail { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class AppSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
