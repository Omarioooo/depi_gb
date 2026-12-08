using Xunit;

namespace Reporting.Tests;

public class ReportsTests
{
    private static readonly Product Bolt = new(Guid.NewGuid(), "BLT-8", "M8 hex bolt", "Fasteners", true);
    private static readonly Product Old = new(Guid.NewGuid(), "OLD-1", "Old part", "Fasteners", false);
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 30, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 5, "out-of-stock")]
    [InlineData(0, 0, "out-of-stock")]
    [InlineData(3, 5, "below-threshold")]
    [InlineData(5, 5, "in-stock")]
    public void Status_follows_quantity_and_threshold(int quantity, int threshold, string status) =>
        Assert.Equal(status, Reports.Status(quantity, threshold));

    [Fact]
    public void Stock_rows_carry_product_details_and_keep_unknown_products()
    {
        var unknown = Guid.NewGuid();
        var rows = Reports.StockRows(
            [new Stock(Bolt.Id, "B-02", 2, 5, Now), new Stock(unknown, "A-01", 9, 0, Now)], [Bolt]);

        var bolt = Assert.Single(rows, r => r.Sku == "BLT-8");
        Assert.Equal(("M8 hex bolt", "Fasteners", "below-threshold"), (bolt.Product, bolt.Category, bolt.Status));
        Assert.Contains(rows, r => r.Product == unknown.ToString() && r.Sku == "");
    }

    [Fact]
    public void Summary_counts_active_products_and_low_stock()
    {
        var summary = Reports.Summarize([Bolt, Old],
            [new Stock(Bolt.Id, "A-01", 10, 5, Now), new Stock(Bolt.Id, "B-02", 2, 5, Now), new Stock(Old.Id, "C-01", 0, 0, Now)], Now);

        Assert.Equal((1, 3, 12, 1, 1), (summary.ActiveProducts, summary.StockLocations, summary.TotalQuantity, summary.BelowThreshold, summary.OutOfStock));
        Assert.Equal(["B-02", "C-01"], summary.LowStock.Select(r => r.Location).Order());
    }

    [Fact]
    public void Movement_rows_are_newest_first()
    {
        var rows = Reports.MovementRows(
        [
            new Movement(Bolt.Id, "A-01", "In", 10, 10, null, null, "test.manager", Now.AddDays(-1)),
            new Movement(Bolt.Id, "A-01", "Out", 3, 7, null, null, "test.staff", Now)
        ], [Bolt]);

        Assert.Equal(["Out", "In"], rows.Select(r => r.Type));
    }

    [Fact]
    public void Csv_quotes_special_text_blocks_formulas_and_keeps_numbers()
    {
        var csv = Reports.Csv([new MovementRow(Now, "BLT-8", "Bolt, \"M8\"", "A-01", "Adjustment", -4, 6, "=HYPERLINK(\"x\")", null, "test.manager")]);
        var lines = csv.TrimEnd().Split(Environment.NewLine);

        Assert.Equal("OccurredAt,Sku,Product,Location,Type,Quantity,QuantityAfter,Reason,Reference,PerformedBy", lines[0]);
        Assert.Equal("2026-12-05 10:30:00,BLT-8,\"Bolt, \"\"M8\"\"\",A-01,Adjustment,-4,6,\"'=HYPERLINK(\"\"x\"\")\",,test.manager", lines[1]);
    }
}
