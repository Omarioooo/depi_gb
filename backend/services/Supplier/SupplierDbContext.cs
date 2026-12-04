using Microsoft.EntityFrameworkCore;

namespace Supplier;

public sealed class SupplierDbContext(DbContextOptions<SupplierDbContext> options) : DbContext(options)
{
    public DbSet<SupplierItem> Suppliers => Set<SupplierItem>();
    public DbSet<SupplierProduct> SupplierProducts => Set<SupplierProduct>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var supplier = modelBuilder.Entity<SupplierItem>();
        supplier.ToTable("suppliers");
        supplier.HasKey(s => s.Id);
        supplier.Property(s => s.Name).HasMaxLength(200).IsRequired();
        supplier.Property(s => s.ContactName).HasMaxLength(200);
        supplier.Property(s => s.Email).HasMaxLength(254);
        supplier.Property(s => s.Phone).HasMaxLength(40);
        supplier.Property(s => s.Address).HasMaxLength(500);
        supplier.Property(s => s.CreatedBy).HasMaxLength(200);
        supplier.Property(s => s.UpdatedBy).HasMaxLength(200);
        supplier.HasIndex(s => s.Name);

        var link = modelBuilder.Entity<SupplierProduct>();
        link.ToTable("supplier_products");
        link.HasKey(l => new { l.SupplierId, l.ProductId });
        link.HasIndex(l => l.ProductId);
        link.HasOne<SupplierItem>().WithMany().HasForeignKey(l => l.SupplierId);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<SupplierItem>())
        {
            if (entry.State == EntityState.Added) entry.Entity.CreatedAt = now;
            if (entry.State is EntityState.Added or EntityState.Modified) entry.Entity.UpdatedAt = now;
            if (entry.State == EntityState.Modified) entry.Property(s => s.CreatedAt).IsModified = false;
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
