using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Prometheus;

namespace DepiGb.Shared;

public static class Observability
{
    public const string CorrelationHeader = "X-Correlation-ID";

    /// <summary>
    /// Reuses the caller's correlation ID or creates one, echoes it on the response and puts it
    /// on every log line of the request, then records HTTP metrics. Call it before authentication
    /// so rejected requests are traced and counted too.
    /// </summary>
    public static IApplicationBuilder UseDepiObservability(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Request");

        app.Use(async (context, next) =>
        {
            var id = context.Request.Headers[CorrelationHeader].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(id) || id.Length > 100) id = Guid.NewGuid().ToString();

            // Setting it on the request makes YARP forward it to the service.
            context.Request.Headers[CorrelationHeader] = id;
            context.Response.Headers[CorrelationHeader] = id;

            using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
                await next();
        });

        return app.UseHttpMetrics();
    }

    /// <summary>Exposes Prometheus metrics at /metrics.</summary>
    public static IEndpointConventionBuilder MapDepiMetrics(this IEndpointRouteBuilder routes) =>
        routes.MapMetrics();
}

/// <summary>The one JSON error shape every service and the gateway return.</summary>
public static class ApiErrors
{
    public static Task WriteAsync(HttpContext context, int status, string code, string message)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new { code, message });
    }
}
