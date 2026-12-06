using DepiGb.Shared;
using Microsoft.EntityFrameworkCore;

namespace Notification;

public enum EventResult { Created, Updated, Resolved, Ignored, Duplicate, Stale }

public sealed class AlertService(NotificationDbContext db, TimeProvider clock)
{
    public static bool IsLow(int quantity, int threshold) => threshold > 0 && quantity < threshold;

    /// <summary>
    /// Raises, updates or resolves the alert for one stock item. The alert change and the record of
    /// the event commit together, so a redelivered event is a no-op.
    /// shortcut: processed_events is never pruned, delete rows older than the broker's redelivery window if it grows large.
    /// </summary>
    public async Task<EventResult> HandleStockChangedAsync(EventEnvelope<StockChanged> envelope, CancellationToken ct)
    {
        if (await db.ProcessedEvents.AnyAsync(p => p.EventId == envelope.EventId, ct)) return EventResult.Duplicate;

        var now = clock.GetUtcNow();
        db.ProcessedEvents.Add(new ProcessedEvent { EventId = envelope.EventId, EventType = envelope.EventType, ProcessedAt = now });

        var stock = envelope.Payload;
        var latest = await db.Alerts
            .Where(a => a.StockItemId == stock.StockItemId)
            .OrderByDescending(a => a.LastEventAt)
            .FirstOrDefaultAsync(ct);
        var open = latest is { Status: not AlertStatus.Resolved } ? latest : null;

        EventResult result;
        if (latest is not null && envelope.OccurredAt <= latest.LastEventAt)
        {
            result = EventResult.Stale;
        }
        else if (IsLow(stock.QuantityAfter, stock.Threshold))
        {
            if (open is null)
            {
                open = new Alert
                {
                    StockItemId = stock.StockItemId,
                    ProductId = stock.ProductId,
                    Location = stock.Location,
                    CreatedAt = now
                };
                db.Alerts.Add(open);
                result = EventResult.Created;
            }
            else
            {
                result = EventResult.Updated;
            }
            Apply(open, stock, envelope.OccurredAt, now);
        }
        else if (open is not null)
        {
            Apply(open, stock, envelope.OccurredAt, now);
            open.Status = AlertStatus.Resolved;
            open.ResolvedAt = now;
            result = EventResult.Resolved;
        }
        else
        {
            result = EventResult.Ignored;
        }

        await db.SaveChangesAsync(ct);
        return result;
    }

    private static void Apply(Alert alert, StockChanged stock, DateTimeOffset occurredAt, DateTimeOffset now)
    {
        alert.CurrentQuantity = stock.QuantityAfter;
        alert.Threshold = stock.Threshold;
        alert.LastEventAt = occurredAt;
        alert.UpdatedAt = now;
    }

    public async Task<AlertListResponse> ListAsync(
        int page, int pageSize, AlertStatus? status, string? location, Guid? productId, CancellationToken ct)
    {
        var query = db.Alerts.AsNoTracking();
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(location)) query = query.Where(a => a.Location == location.Trim());
        if (productId.HasValue) query = query.Where(a => a.ProductId == productId.Value);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new AlertListResponse(items, page, pageSize, total);
    }

    /// <summary>Null alert and null error means not found. Acknowledging twice returns the same alert.</summary>
    public async Task<(Alert? Alert, ApiError? Error)> AcknowledgeAsync(Guid id, string? user, CancellationToken ct)
    {
        var alert = await db.Alerts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (alert is null) return (null, null);
        if (alert.Status == AlertStatus.Resolved)
            return (null, new ApiError("alert_resolved", "This alert is already resolved."));
        if (alert.Status == AlertStatus.Acknowledged) return (alert, null);

        var now = clock.GetUtcNow();
        alert.Status = AlertStatus.Acknowledged;
        alert.AcknowledgedAt = now;
        alert.AcknowledgedBy = user;
        alert.UpdatedAt = now;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return (null, new ApiError("concurrent_update", "The alert changed while you were acknowledging it. Reload and try again."));
        }
        return (alert, null);
    }

    public Task<int> CountActiveAsync(CancellationToken ct) => db.Alerts.CountAsync(a => a.Status == AlertStatus.Active, ct);
}
