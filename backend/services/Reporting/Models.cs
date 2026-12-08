namespace Reporting;

public sealed record ApiError(string Code, string Message);

/// <summary>A failure the endpoint turns into an error response, such as an unreachable source service.</summary>
public sealed class ReportException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

// What Product and Inventory return. Only the fields the reports use.
public sealed record PageOf<T>(List<T> Items, int Page, int PageSize, int TotalCount);
public sealed record Product(Guid Id, string Sku, string Name, string Category, bool IsActive);
public sealed record Stock(Guid ProductId, string Location, int Quantity, int Threshold, DateTimeOffset UpdatedAt);
public sealed record Movement(
    Guid ProductId, string Location, string Type, int Quantity, int QuantityAfter,
    string? Reason, string? Reference, string? PerformedBy, DateTimeOffset OccurredAt);

// Report rows. Property order is the CSV column order.
public sealed record StockRow(
    string Sku, string Product, string Category, string Location, int Quantity, int Threshold, string Status,
    DateTimeOffset UpdatedAt);
public sealed record MovementRow(
    DateTimeOffset OccurredAt, string Sku, string Product, string Location, string Type, int Quantity,
    int QuantityAfter, string? Reason, string? Reference, string? PerformedBy);

public sealed record Report<T>(
    string Title, DateTimeOffset? From, DateTimeOffset? To, DateTimeOffset GeneratedAt,
    int Page, int PageSize, int TotalCount, IReadOnlyList<T> Items);

public sealed record Summary(
    DateTimeOffset GeneratedAt, int ActiveProducts, int StockLocations, int TotalQuantity,
    int BelowThreshold, int OutOfStock, IReadOnlyList<StockRow> LowStock);
