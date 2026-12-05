using DepiGb.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Notification.Tests;

// shortcut: in-memory provider, so the Postgres "one open alert per stock item" index and xmin checks are not exercised.
public class AlertServiceTests
{
    private static readonly Guid StockItem = Guid.NewGuid();
    private static readonly Guid Product = Guid.NewGuid();
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private static AlertService NewService(out NotificationDbContext db)
    {
        db = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        return new AlertService(db, TimeProvider.System);
    }

    private static EventEnvelope<StockChanged> Event(int quantityAfter, int threshold, int minute, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), EventTypes.StockChanged, T0.AddMinutes(minute), 1,
            new StockChanged(StockItem, Product, "A-01", "Out", 1, quantityAfter, threshold, Guid.NewGuid(), null));

    [Fact]
    public async Task Low_stock_raises_one_alert_and_a_repeated_event_changes_nothing()
    {
        var service = NewService(out var db);
        var low = Event(3, 5, 1);

        Assert.Equal(EventResult.Created, await service.HandleStockChangedAsync(low, default));
        Assert.Equal(EventResult.Duplicate, await service.HandleStockChangedAsync(low, default));

        var alert = Assert.Single(db.Alerts);
        Assert.Equal((AlertStatus.Active, 3, 5, "A-01"), (alert.Status, alert.CurrentQuantity, alert.Threshold, alert.Location));
    }

    [Fact]
    public async Task Alert_follows_stock_and_resolves_when_it_recovers()
    {
        var service = NewService(out var db);
        await service.HandleStockChangedAsync(Event(3, 5, 1), default);

        Assert.Equal(EventResult.Updated, await service.HandleStockChangedAsync(Event(1, 5, 2), default));
        Assert.Equal(1, db.Alerts.Single().CurrentQuantity);

        Assert.Equal(EventResult.Resolved, await service.HandleStockChangedAsync(Event(8, 5, 3), default));
        var alert = db.Alerts.Single();
        Assert.Equal((AlertStatus.Resolved, 8), (alert.Status, alert.CurrentQuantity));
        Assert.NotNull(alert.ResolvedAt);

        // Dropping low again later opens a new alert instead of reopening the resolved one.
        Assert.Equal(EventResult.Created, await service.HandleStockChangedAsync(Event(2, 5, 4), default));
        Assert.Equal(2, db.Alerts.Count());
    }

    [Fact]
    public async Task Healthy_stock_and_zero_threshold_raise_nothing_and_late_events_are_ignored()
    {
        var service = NewService(out var db);
        Assert.Equal(EventResult.Ignored, await service.HandleStockChangedAsync(Event(10, 5, 1), default));
        Assert.Equal(EventResult.Ignored, await service.HandleStockChangedAsync(Event(0, 0, 2), default));

        await service.HandleStockChangedAsync(Event(2, 5, 5), default);
        Assert.Equal(EventResult.Stale, await service.HandleStockChangedAsync(Event(9, 5, 4), default));
        Assert.Equal(AlertStatus.Active, db.Alerts.Single().Status);
    }

    [Fact]
    public async Task Acknowledge_keeps_the_alert_open_until_stock_recovers()
    {
        var service = NewService(out var db);
        await service.HandleStockChangedAsync(Event(3, 5, 1), default);
        var id = db.Alerts.Single().Id;

        var (alert, error) = await service.AcknowledgeAsync(id, "test.staff", default);
        Assert.Null(error);
        Assert.Equal((AlertStatus.Acknowledged, "test.staff"), (alert!.Status, alert.AcknowledgedBy));
        Assert.Equal(AlertStatus.Acknowledged, (await service.AcknowledgeAsync(id, "test.manager", default)).Alert!.Status);
        Assert.Equal(0, await service.CountActiveAsync(default));

        // Still low: the acknowledged alert is updated, not duplicated.
        Assert.Equal(EventResult.Updated, await service.HandleStockChangedAsync(Event(1, 5, 2), default));
        await service.HandleStockChangedAsync(Event(9, 5, 3), default);
        Assert.Equal("alert_resolved", (await service.AcknowledgeAsync(id, "test.staff", default)).Error!.Code);
        Assert.Equal((null, null), await service.AcknowledgeAsync(Guid.NewGuid(), "test.staff", default));
    }

    [Fact]
    public async Task List_filters_by_status_and_location()
    {
        var service = NewService(out _);
        await service.HandleStockChangedAsync(Event(3, 5, 1), default);

        Assert.Equal(1, (await service.ListAsync(1, 20, AlertStatus.Active, "A-01", null, default)).TotalCount);
        Assert.Equal(0, (await service.ListAsync(1, 20, AlertStatus.Resolved, null, null, default)).TotalCount);
        Assert.Equal(0, (await service.ListAsync(1, 20, null, "B-02", null, default)).TotalCount);
    }
}
