using DepiGb.Shared;
using Inventory;
using Inventory.DTOs;
using Inventory.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Inventory.Tests;

// shortcut: uses the in-memory provider, so Postgres-only behaviour (xmin concurrency, unique-violation
// races) is not covered. Add Testcontainers-based tests before relying on those paths.
public class InventoryTests
{
    private static readonly Guid Product = Guid.NewGuid();

    private static InventoryDbContext NewDb() =>
        new(new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static StockOperationRequest Op(int quantity, int? threshold = null, string location = "A-01") =>
        new(Product, location, quantity, "REF-1", "staff", null, threshold);

    [Fact]
    public async Task StockIn_writes_quantity_movement_and_event_together()
    {
        using var db = NewDb();

        var (movement, error) = await new StockService(db).StockInAsync(Op(10), null, default);

        Assert.Null(error);
        Assert.Equal(10, movement!.QuantityAfter);
        Assert.Equal(10, db.StockItems.Single().Quantity);
        Assert.Single(db.StockMovements);
        Assert.Equal(EventTypes.StockChanged, db.OutboxMessages.Single().EventType);
    }

    [Fact]
    public async Task StockOut_beyond_available_is_rejected_and_leaves_no_trace()
    {
        using var db = NewDb();
        var service = new StockService(db);
        await service.StockInAsync(Op(5), null, default);

        var (movement, error, _) = await service.StockOutAsync(Op(6), null, default);

        Assert.Null(movement);
        Assert.Equal("insufficient_stock", error!.Code);
        Assert.Equal(5, db.StockItems.Single().Quantity);
        Assert.Single(db.StockMovements);
        Assert.Single(db.OutboxMessages);
    }

    [Fact]
    public async Task Same_idempotency_key_does_not_repeat_the_movement()
    {
        using var db = NewDb();
        var service = new StockService(db);

        var (first, _) = await service.StockInAsync(Op(10), "key-1", default);
        var (second, _) = await service.StockInAsync(Op(10), "key-1", default);

        Assert.Equal(first!.Id, second!.Id);
        Assert.Equal(10, db.StockItems.Single().Quantity);
        Assert.Single(db.StockMovements);
        Assert.Single(db.OutboxMessages);
    }

    [Fact]
    public async Task Crossing_below_the_threshold_emits_one_low_stock_event()
    {
        using var db = NewDb();
        var service = new StockService(db);
        await service.StockInAsync(Op(10, threshold: 5), null, default);

        await service.StockOutAsync(Op(3), null, default); // 7: still above
        await service.StockOutAsync(Op(3), null, default); // 4: crosses
        await service.StockOutAsync(Op(1), null, default); // 3: already below

        Assert.Single(db.OutboxMessages.Where(m => m.EventType == EventTypes.StockBelowThreshold));
    }

    [Fact]
    public async Task Transfer_moves_stock_between_locations_with_two_movements()
    {
        using var db = NewDb();
        var service = new StockService(db);
        await service.StockInAsync(Op(10), null, default);

        var (movements, error, _) = await service.TransferAsync(
            new TransferStockRequest(Product, "A-01", "B-02", 4, "TR-1", "staff", null), null, default);

        Assert.Null(error);
        Assert.Equal(2, movements!.Count);
        Assert.Equal(6, db.StockItems.Single(s => s.Location == "A-01").Quantity);
        Assert.Equal(4, db.StockItems.Single(s => s.Location == "B-02").Quantity);
        Assert.Equal(10, db.StockItems.Sum(s => s.Quantity));
    }
}
