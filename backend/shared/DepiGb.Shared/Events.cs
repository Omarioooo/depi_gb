namespace DepiGb.Shared;

/// <summary>Event types published on the message bus. Used as the routing key.</summary>
public static class EventTypes
{
    public const string StockChanged = "inventory.stock-changed";
    public const string StockBelowThreshold = "inventory.stock-below-threshold";
    public const string GoodsReceived = "procurement.goods-received";
}

/// <summary>
/// Envelope every event travels in (FR-COM-04). Consumers deduplicate on <see cref="EventId"/>.
/// Payloads carry business identifiers only: no credentials or personal data (FR-COM-05).
/// </summary>
public sealed record EventEnvelope<TPayload>(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredAt,
    int SchemaVersion,
    TPayload Payload)
{
    public const int CurrentSchemaVersion = 1;

    public static EventEnvelope<TPayload> Create(string eventType, TPayload payload) =>
        new(Guid.NewGuid(), eventType, DateTimeOffset.UtcNow, CurrentSchemaVersion, payload);
}

/// <summary>Published after any committed stock change. Quantities are absolute, not deltas.</summary>
public sealed record StockChanged(
    Guid StockItemId,
    Guid ProductId,
    string Location,
    string MovementType,
    int QuantityChange,
    int QuantityAfter,
    int Threshold,
    Guid OperationId,
    string? Reference);

/// <summary>Published when a location's quantity drops below its configured threshold.</summary>
public sealed record StockBelowThreshold(
    Guid StockItemId,
    Guid ProductId,
    string Location,
    int Quantity,
    int Threshold);

/// <summary>Published by Procurement once a receipt has been applied to inventory.</summary>
public sealed record GoodsReceived(
    Guid PurchaseOrderId,
    Guid ReceiptId,
    Guid ProductId,
    string Location,
    int Quantity);
