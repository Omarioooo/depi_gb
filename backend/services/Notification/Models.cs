namespace Notification;

public enum AlertStatus { Active, Acknowledged, Resolved }

/// <summary>A low-stock alert for one stock item (a product at a location).</summary>
public sealed class Alert
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StockItemId { get; set; }
    public Guid ProductId { get; set; }
    public string Location { get; set; } = string.Empty;
    public int CurrentQuantity { get; set; }
    public int Threshold { get; set; }
    public AlertStatus Status { get; set; } = AlertStatus.Active;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public string? AcknowledgedBy { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }

    /// <summary>When the newest stock event applied to this alert happened, so an older event arriving late is ignored.</summary>
    public DateTimeOffset LastEventAt { get; set; }

    // Maps to the PostgreSQL xmin system column; guards against lost updates.
    public uint Version { get; set; }
}

/// <summary>An event already handled. A redelivered event finds its ID here and changes nothing.</summary>
public sealed class ProcessedEvent
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public DateTimeOffset ProcessedAt { get; set; }
}

public sealed record ApiError(string Code, string Message);

public sealed record AlertListResponse(IReadOnlyList<Alert> Items, int Page, int PageSize, int TotalCount);
