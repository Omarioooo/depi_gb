using System.Globalization;
using System.Text;

namespace Reporting;

/// <summary>Builds report rows from what Product and Inventory return. No I/O, so it is tested directly.</summary>
public static class Reports
{
    public static readonly string[] StockStatuses = ["in-stock", "below-threshold", "out-of-stock"];

    public static string Status(int quantity, int threshold) =>
        quantity == 0 ? "out-of-stock" : quantity < threshold ? "below-threshold" : "in-stock";

    public static List<StockRow> StockRows(IEnumerable<Stock> stock, IReadOnlyList<Product> products)
    {
        var byId = products.ToDictionary(p => p.Id);
        return stock
            .Select(s =>
            {
                byId.TryGetValue(s.ProductId, out var p);
                return new StockRow(p?.Sku ?? "", p?.Name ?? s.ProductId.ToString(), p?.Category ?? "", s.Location,
                    s.Quantity, s.Threshold, Status(s.Quantity, s.Threshold), s.UpdatedAt);
            })
            .OrderBy(r => r.Product, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Location, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static List<MovementRow> MovementRows(IEnumerable<Movement> movements, IReadOnlyList<Product> products)
    {
        var byId = products.ToDictionary(p => p.Id);
        return movements
            .Select(m =>
            {
                byId.TryGetValue(m.ProductId, out var p);
                return new MovementRow(m.OccurredAt, p?.Sku ?? "", p?.Name ?? m.ProductId.ToString(), m.Location, m.Type,
                    m.Quantity, m.QuantityAfter, m.Reason, m.Reference, m.PerformedBy);
            })
            .OrderByDescending(r => r.OccurredAt)
            .ToList();
    }

    public static Summary Summarize(IReadOnlyList<Product> products, IReadOnlyList<Stock> stock, DateTimeOffset now)
    {
        var rows = StockRows(stock, products);
        return new Summary(now,
            products.Count(p => p.IsActive),
            rows.Count,
            rows.Sum(r => r.Quantity),
            rows.Count(r => r.Status == "below-threshold"),
            rows.Count(r => r.Status == "out-of-stock"),
            rows.Where(r => r.Status != "in-stock").ToList());
    }

    /// <summary>One header row of property names, then one line per row. Dates are UTC.</summary>
    public static string Csv<T>(IEnumerable<T> rows)
    {
        var props = typeof(T).GetProperties();
        var csv = new StringBuilder().AppendLine(string.Join(',', props.Select(p => p.Name)));
        foreach (var row in rows) csv.AppendLine(string.Join(',', props.Select(p => Cell(p.GetValue(row)))));
        return csv.ToString();
    }

    private static string Cell(object? value)
    {
        var text = value switch
        {
            null => "",
            DateTimeOffset d => d.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
        // Text typed by users (names, reasons) must not run as a formula when the file is opened in a spreadsheet.
        if (value is string && text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text;
        return text.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
    }
}
