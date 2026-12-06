using System.Net.Http.Json;
using System.Text.Json;
using DepiGb.Shared;

namespace Reporting;

/// <summary>Reads Product and Inventory through their APIs with the caller's own token. Reporting has no tables of its own.</summary>
public sealed class Sources(IHttpClientFactory factory, IHttpContextAccessor httpContext, ILogger<Sources> logger)
{
    // shortcut: every report reads all matching pages live (at most 50 x 100 rows); switch to an event-fed read model if data outgrows that.
    private const int MaxPages = 50;
    private const int PageSize = 100;

    public Task<List<Product>> ProductsAsync(CancellationToken ct) => AllAsync<Product>("product", "api/products?", ct);

    public Task<List<Stock>> StockAsync(Guid? productId, string? location, CancellationToken ct) =>
        AllAsync<Stock>("inventory", "api/inventory?" + Query(("productId", productId?.ToString()), ("location", location)), ct);

    public Task<List<Movement>> MovementsAsync(
        DateTimeOffset from, DateTimeOffset to, Guid? productId, string? location, string? type, CancellationToken ct) =>
        AllAsync<Movement>("inventory", "api/inventory/movements?" + Query(
            ("from", from.ToString("O")), ("to", to.ToString("O")), ("productId", productId?.ToString()),
            ("location", location), ("type", type)), ct);

    private static string Query(params (string Key, string? Value)[] pairs) =>
        string.Concat(pairs.Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!.Trim())}&"));

    private async Task<List<T>> AllAsync<T>(string source, string path, CancellationToken ct)
    {
        var http = factory.CreateClient(source);
        var all = new List<T>();
        for (var page = 1; page <= MaxPages; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{path}page={page}&pageSize={PageSize}");
            var headers = httpContext.HttpContext?.Request.Headers;
            var authorization = headers?.Authorization.ToString();
            if (!string.IsNullOrEmpty(authorization)) request.Headers.TryAddWithoutValidation("Authorization", authorization);
            var correlation = headers?[Observability.CorrelationHeader].ToString();
            if (!string.IsNullOrEmpty(correlation)) request.Headers.TryAddWithoutValidation(Observability.CorrelationHeader, correlation);

            PageOf<T>? body;
            try
            {
                using var response = await http.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("{Source} service returned {Status} for {Path}.", source, (int)response.StatusCode, path);
                    throw Unavailable(source);
                }
                body = await response.Content.ReadFromJsonAsync<PageOf<T>>(JsonSerializerOptions.Web, ct);
            }
            catch (Exception exception) when (
                !ct.IsCancellationRequested && exception is HttpRequestException or TaskCanceledException or JsonException)
            {
                logger.LogWarning(exception, "Could not read from the {Source} service.", source);
                throw Unavailable(source);
            }

            if (body is null) throw Unavailable(source);
            all.AddRange(body.Items);
            if (body.Items.Count == 0 || all.Count >= body.TotalCount) return all;
        }
        throw new ReportException(StatusCodes.Status422UnprocessableEntity, "report_too_large",
            $"The report has more than {MaxPages * PageSize} rows. Narrow the filters and try again.");
    }

    private static ReportException Unavailable(string source) =>
        new(StatusCodes.Status503ServiceUnavailable, $"{source}_service_unavailable",
            $"The {source} service is unavailable, so the report cannot be generated. Try again shortly.");
}
