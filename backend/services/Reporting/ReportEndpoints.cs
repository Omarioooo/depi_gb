using System.Text;
using DepiGb.Shared;

namespace Reporting;

public static class ReportEndpoints
{
    private static readonly string[] MovementTypes = ["In", "Out", "Adjustment", "TransferOut", "TransferIn"];

    public static RouteGroupBuilder MapReportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/reports").WithTags("Reports").RequireAuthorization(Policies.OperateInventory);

        group.MapGet("/summary", async (Sources sources, TimeProvider clock, CancellationToken ct) =>
        {
            var products = sources.ProductsAsync(ct);
            var stock = sources.StockAsync(null, null, ct);
            return Results.Ok(Reports.Summarize(await products, await stock, clock.GetUtcNow()));
        }).WithName("SummaryReport").Produces<Summary>();

        group.MapGet("/inventory", async (
            Sources sources, TimeProvider clock, Guid? productId, string? category, string? location, string? stockStatus,
            int? page, int? pageSize, string? format, CancellationToken ct) =>
        {
            var status = stockStatus?.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(status) && !Reports.StockStatuses.Contains(status))
                return Results.BadRequest(new ApiError("invalid_stock_status", "stockStatus must be one of: in-stock, below-threshold, out-of-stock."));
            if (Invalid(page, pageSize, format) is { } error) return error;

            var products = await sources.ProductsAsync(ct);
            var rows = Reports.StockRows(await sources.StockAsync(productId, location, ct), products)
                .Where(r => string.IsNullOrWhiteSpace(category) || string.Equals(r.Category, category.Trim(), StringComparison.OrdinalIgnoreCase))
                .Where(r => string.IsNullOrEmpty(status) || r.Status == status)
                .ToList();
            return Respond("Inventory report", "inventory", rows, page, pageSize, format, null, null, clock.GetUtcNow());
        }).WithName("InventoryReport").Produces<Report<StockRow>>();

        group.MapGet("/movements", async (
            Sources sources, TimeProvider clock, DateTimeOffset? from, DateTimeOffset? to, Guid? productId, string? location,
            string? type, int? page, int? pageSize, string? format, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow();
            var end = to ?? now;
            if (from is null)
                return Results.BadRequest(new ApiError("invalid_date_range", "from is required for a stock movement report."));
            if (from > end)
                return Results.BadRequest(new ApiError("invalid_date_range", "from must be earlier than or equal to to."));
            if (!string.IsNullOrWhiteSpace(type) && !MovementTypes.Contains(type.Trim()))
                return Results.BadRequest(new ApiError("invalid_type", "type must be one of: " + string.Join(", ", MovementTypes) + "."));
            if (Invalid(page, pageSize, format) is { } error) return error;

            var products = sources.ProductsAsync(ct);
            var movements = sources.MovementsAsync(from.Value, end, productId, location, type, ct);
            var rows = Reports.MovementRows(await movements, await products);
            return Respond("Stock movements", "movements", rows, page, pageSize, format, from, end, now);
        }).WithName("MovementReport").Produces<Report<MovementRow>>();

        group.MapGet("/low-stock", async (
            Sources sources, TimeProvider clock, int? page, int? pageSize, string? format, CancellationToken ct) =>
        {
            if (Invalid(page, pageSize, format) is { } error) return error;
            var products = sources.ProductsAsync(ct);
            var stock = sources.StockAsync(null, null, ct);
            var rows = Reports.StockRows(await stock, await products).Where(r => r.Status != "in-stock").ToList();
            return Respond("Low stock", "low-stock", rows, page, pageSize, format, null, null, clock.GetUtcNow());
        }).WithName("LowStockReport").Produces<Report<StockRow>>();

        return group;
    }

    private static IResult? Invalid(int? page, int? pageSize, string? format)
    {
        if (page is < 1 || pageSize is < 1 or > 100)
            return Results.BadRequest(new ApiError("invalid_pagination", "Page must be positive and pageSize must be between 1 and 100."));
        if (format is not (null or "json" or "csv"))
            return Results.BadRequest(new ApiError("invalid_format", "format must be json or csv."));
        return null;
    }

    /// <summary>CSV is the whole report as a download; JSON is one page with the period and generation time.</summary>
    private static IResult Respond<T>(
        string title, string file, List<T> rows, int? page, int? pageSize, string? format,
        DateTimeOffset? from, DateTimeOffset? to, DateTimeOffset generatedAt)
    {
        if (format == "csv")
        {
            var period = from is null ? "" : $"-{from:yyyyMMdd}-to-{to:yyyyMMdd}";
            return Results.File(Encoding.UTF8.GetBytes(Reports.Csv(rows)), "text/csv; charset=utf-8",
                $"{file}{period}-generated-{generatedAt:yyyyMMdd-HHmm}.csv");
        }
        var current = page ?? 1;
        var size = pageSize ?? 20;
        return Results.Ok(new Report<T>(title, from, to, generatedAt, current, size, rows.Count,
            rows.Skip((current - 1) * size).Take(size).ToList()));
    }
}
