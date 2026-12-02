using Microsoft.EntityFrameworkCore;

namespace Product.Services;

public sealed class DeactivateProductService(ProductDbContext db)
{
    public async Task<bool> ExecuteAsync(Guid id, string? actor, CancellationToken cancellationToken)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (product is null) return false;

        if (product.IsActive)
        {
            product.IsActive = false;
            product.UpdatedBy = actor;
            await db.SaveChangesAsync(cancellationToken);
        }

        return true;
    }
}
