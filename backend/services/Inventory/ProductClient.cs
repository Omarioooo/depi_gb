using System.Net;
using System.Text.Json;
using DepiGb.Shared;

namespace Inventory;

public enum ProductStatus { Active, Inactive, NotFound, Unavailable }

/// <summary>Asks the Product service whether a product exists and is active. Product IDs are the only link between the two.</summary>
public sealed class ProductClient(HttpClient http, IHttpContextAccessor httpContext, ILogger<ProductClient> logger)
{
    public async Task<ProductStatus> GetStatusAsync(Guid productId, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"api/products/{productId}");

            // The Product service authenticates its callers, so pass on the caller's own token.
            var headers = httpContext.HttpContext?.Request.Headers;
            var authorization = headers?.Authorization.ToString();
            if (!string.IsNullOrEmpty(authorization)) request.Headers.TryAddWithoutValidation("Authorization", authorization);
            var correlation = headers?[Observability.CorrelationHeader].ToString();
            if (!string.IsNullOrEmpty(correlation)) request.Headers.TryAddWithoutValidation(Observability.CorrelationHeader, correlation);

            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound) return ProductStatus.NotFound;
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Product service returned {Status} for product {ProductId}.", (int)response.StatusCode, productId);
                return ProductStatus.Unavailable;
            }

            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return json.RootElement.GetProperty("isActive").GetBoolean() ? ProductStatus.Active : ProductStatus.Inactive;
        }
        catch (Exception exception) when (
            !cancellationToken.IsCancellationRequested
            && exception is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            logger.LogWarning(exception, "Could not reach the Product service.");
            return ProductStatus.Unavailable;
        }
    }
}
