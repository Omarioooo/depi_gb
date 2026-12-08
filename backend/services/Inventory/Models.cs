using System.ComponentModel.DataAnnotations;

namespace Inventory;

public enum MovementType
{
    In,
    Out,
    Adjustment,
    TransferOut,
    TransferIn
}

/// <summary>A storage location (shelf, bin, zone). Stock can only be placed in a location that exists here.</summary>
public sealed class StorageLocation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(100)]
    public string Code { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class StockItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductId { get; set; }

    [Required, MaxLength(100)]
    public string Location { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public int Threshold { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Maps to the PostgreSQL xmin system column; guards against lost updates.
    public uint Version { get; set; }
}

public sealed class StockMovement
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid StockItemId { get; set; }

    public Guid ProductId { get; set; }

    [Required, MaxLength(100)]
    public string Location { get; set; } = string.Empty;

    public MovementType Type { get; set; }

    /// <summary>Signed change applied to the location: negative for outgoing stock.</summary>
    public int Quantity { get; set; }

    /// <summary>Stock level at the location after the change.</summary>
    public int QuantityAfter { get; set; }

    [MaxLength(500)]
    public string? Reason { get; set; }

    [MaxLength(100)]
    public string? Reference { get; set; }

    [MaxLength(200)]
    public string? PerformedBy { get; set; }

    /// <summary>Links the movements produced by one request, such as both sides of a transfer.</summary>
    public Guid OperationId { get; set; }

    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class IdempotencyRecord
{
    [Required, MaxLength(128)]
    public string Key { get; set; } = string.Empty;

    [Required, MaxLength(32)]
    public string Operation { get; set; } = string.Empty;

    public Guid MovementId { get; set; }

    public Guid OperationId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// An event waiting to be published. It is saved in the same transaction as the stock change,
/// so a committed change always has its event and a rolled-back one never does.
/// </summary>
public sealed class OutboxMessage
{
    /// <summary>Same value as the event's EventId; consumers deduplicate on it.</summary>
    public Guid Id { get; set; }

    [Required, MaxLength(100)]
    public string EventType { get; set; } = string.Empty;

    /// <summary>The full serialized event envelope.</summary>
    [Required]
    public string Payload { get; set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? PublishedAt { get; set; }
}
