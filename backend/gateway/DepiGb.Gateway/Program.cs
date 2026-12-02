using System.Threading.RateLimiting;
using DepiGb.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 1_000_000);

builder.Services.AddDepiAuth(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

// shortcut: one fixed limit per client IP for every route, split per route or per user when needed.
builder.Services.AddRateLimiter(options =>
{
    options.OnRejected = (context, _) => new ValueTask(ApiErrors.WriteAsync(
        context.HttpContext, StatusCodes.Status429TooManyRequests,
        "rate_limited", "Too many requests. Try again later."));
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 100, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// A failed upstream (service down, timeout) becomes the same JSON error shape as everything else.
app.Use(async (context, next) =>
{
    await next();
    if (context.Response.StatusCode is 502 or 503 or 504 && !context.Response.HasStarted)
        await ApiErrors.WriteAsync(context, context.Response.StatusCode,
            "service_unavailable", "The service is temporarily unavailable.");
});

app.UseDepiObservability();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapDepiMetrics().AllowAnonymous();
app.MapReverseProxy();

app.Run();
