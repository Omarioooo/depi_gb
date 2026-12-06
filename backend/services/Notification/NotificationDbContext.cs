using Microsoft.EntityFrameworkCore;

namespace Notification;

public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<ProcessedEvent> ProcessedEvents => Set<ProcessedEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var alert = modelBuilder.Entity<Alert>();
        alert.ToTable("alerts");
        alert.HasKey(a => a.Id);
        alert.Property(a => a.Location).HasMaxLength(100).IsRequired();
        alert.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        alert.Property(a => a.AcknowledgedBy).HasMaxLength(200);
        alert.Property(a => a.Version).IsRowVersion();
        alert.HasIndex(a => new { a.Status, a.CreatedAt });
        // At most one open alert per stock item, even if two consumers race.
        alert.HasIndex(a => a.StockItemId).IsUnique().HasFilter("\"Status\" <> 'Resolved'");

        var processed = modelBuilder.Entity<ProcessedEvent>();
        processed.ToTable("processed_events");
        processed.HasKey(p => p.EventId);
        processed.Property(p => p.EventType).HasMaxLength(100).IsRequired();
    }
}
