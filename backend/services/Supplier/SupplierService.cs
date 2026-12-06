using System.Net.Mail;
using Microsoft.EntityFrameworkCore;

namespace Supplier;

public enum LinkResult { Linked, SupplierNotFound, SupplierInactive }

public sealed class SupplierService(SupplierDbContext db)
{
    /// <summary>Returns the first problem with the request, or null when it can be saved (FR-SUP-07).</summary>
    public static ApiError? Validate(SupplierRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200)
            return new("invalid_name", "Name is required and must be at most 200 characters.");
        if (request.ContactName?.Trim().Length > 200)
            return new("invalid_contact_name", "Contact name must be at most 200 characters.");
        var email = Clean(request.Email);
        if (email is not null && (email.Length > 254 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email))
            return new("invalid_email", "Email must be a valid address.");
        var phone = Clean(request.Phone);
        if (phone is not null && (phone.Length > 40 || !phone.All(c => char.IsDigit(c) || " +-()".Contains(c))))
            return new("invalid_phone", "Phone may contain only digits, spaces and + - ( ), up to 40 characters.");
        if (request.Address?.Trim().Length > 500)
            return new("invalid_address", "Address must be at most 500 characters.");
        return null;
    }

    public async Task<SupplierItem> CreateAsync(SupplierRequest request, string? actor, CancellationToken ct)
    {
        var supplier = new SupplierItem { CreatedBy = actor };
        Apply(supplier, request, actor);
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(ct);
        return supplier;
    }

    public async Task<SupplierListResponse> ListAsync(
        int page, int pageSize, string? search, bool? isActive, Guid? productId, CancellationToken ct)
    {
        var query = db.Suppliers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(s => s.Name.ToLower().Contains(term)
                || (s.ContactName != null && s.ContactName.ToLower().Contains(term))
                || (s.Email != null && s.Email.ToLower().Contains(term)));
        }
        if (isActive.HasValue) query = query.Where(s => s.IsActive == isActive.Value);
        if (productId.HasValue)
            query = query.Where(s => db.SupplierProducts.Any(l => l.SupplierId == s.Id && l.ProductId == productId.Value));

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(s => s.Name).ThenBy(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new SupplierListResponse(items, page, pageSize, total);
    }

    public Task<SupplierItem?> GetAsync(Guid id, CancellationToken ct) =>
        db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<SupplierItem?> UpdateAsync(Guid id, SupplierRequest request, string? actor, CancellationToken ct)
    {
        var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (supplier is null) return null;
        Apply(supplier, request, actor);
        await db.SaveChangesAsync(ct);
        return supplier;
    }

    public async Task<bool> DeactivateAsync(Guid id, string? actor, CancellationToken ct)
    {
        var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (supplier is null) return false;
        if (supplier.IsActive)
        {
            supplier.IsActive = false;
            supplier.UpdatedBy = actor;
            await db.SaveChangesAsync(ct);
        }
        return true;
    }

    /// <summary>Linking twice is harmless: the second call finds the link and changes nothing.</summary>
    // shortcut: the product ID is not checked against the Product service; add a ProductClient call if bad IDs show up.
    public async Task<LinkResult> LinkProductAsync(Guid supplierId, Guid productId, CancellationToken ct)
    {
        var supplier = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == supplierId, ct);
        if (supplier is null) return LinkResult.SupplierNotFound;
        if (!supplier.IsActive) return LinkResult.SupplierInactive;

        if (!await db.SupplierProducts.AnyAsync(l => l.SupplierId == supplierId && l.ProductId == productId, ct))
        {
            db.SupplierProducts.Add(new SupplierProduct { SupplierId = supplierId, ProductId = productId });
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // A concurrent request created the same link; the end state is what the caller asked for.
            }
        }
        return LinkResult.Linked;
    }

    public async Task<bool> UnlinkProductAsync(Guid supplierId, Guid productId, CancellationToken ct)
    {
        if (!await db.Suppliers.AnyAsync(s => s.Id == supplierId, ct)) return false;
        var link = await db.SupplierProducts.FirstOrDefaultAsync(l => l.SupplierId == supplierId && l.ProductId == productId, ct);
        if (link is not null)
        {
            db.SupplierProducts.Remove(link);
            await db.SaveChangesAsync(ct);
        }
        return true;
    }

    public async Task<List<Guid>?> ListProductIdsAsync(Guid supplierId, CancellationToken ct)
    {
        if (!await db.Suppliers.AnyAsync(s => s.Id == supplierId, ct)) return null;
        return await db.SupplierProducts.Where(l => l.SupplierId == supplierId)
            .OrderBy(l => l.LinkedAt).Select(l => l.ProductId).ToListAsync(ct);
    }

    private static void Apply(SupplierItem supplier, SupplierRequest request, string? actor)
    {
        supplier.Name = request.Name.Trim();
        supplier.ContactName = Clean(request.ContactName);
        supplier.Email = Clean(request.Email);
        supplier.Phone = Clean(request.Phone);
        supplier.Address = Clean(request.Address);
        supplier.UpdatedBy = actor;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
