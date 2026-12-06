namespace Supplier;

public sealed class SupplierItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }

    /// <summary>Suppliers are never deleted, so purchase orders keep a valid reference (FR-SUP-08).</summary>
    public bool IsActive { get; set; } = true;

    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>"This supplier sells this product." The product ID is an opaque reference to the Product service.</summary>
public sealed class SupplierProduct
{
    public Guid SupplierId { get; set; }
    public Guid ProductId { get; set; }
    public DateTimeOffset LinkedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record SupplierRequest(string Name, string? ContactName, string? Email, string? Phone, string? Address);

public sealed record SupplierListResponse(IReadOnlyList<SupplierItem> Items, int Page, int PageSize, int TotalCount);

public sealed record ApiError(string Code, string Message);
