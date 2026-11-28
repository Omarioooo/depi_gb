using System.Text.Json;
using KeycloakAuthService.Application.Results;

namespace KeycloakAuthService.API.Middleware;

/// <summary>
/// Writes the shared API envelope to the current response. Responses that already
/// started are left untouched, because their body cannot be replaced safely.
/// </summary>
internal static class ApiResponseWriter
{
    public static async Task WriteAsync(
        HttpContext context,
        int statusCode,
        ApiResponse<object> response,
        CancellationToken cancellationToken = default)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        await context.Response.WriteAsJsonAsync(
            response,
            JsonSerializerOptions.Web,
            cancellationToken);
    }
}
