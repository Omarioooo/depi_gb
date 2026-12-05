using DepiGb.Shared;
using Reporting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddDepiAuth(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<Sources>();

foreach (var (client, key) in new[] { ("product", "Services:Product"), ("inventory", "Services:Inventory") })
{
    var url = builder.Configuration[key]
        ?? throw new InvalidOperationException($"Configure {key} ({key.Replace(":", "__")}) for the Reporting service.");
    builder.Services.AddHttpClient(client, http =>
    {
        http.BaseAddress = new Uri(url.TrimEnd('/') + "/");
        http.Timeout = TimeSpan.FromSeconds(10);
    });
}

var app = builder.Build();

app.UseDepiObservability();
app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (ReportException e) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = e.Status;
        await context.Response.WriteAsJsonAsync(new ApiError(e.Code, e.Message));
    }
});

if (app.Environment.IsDevelopment()) app.MapOpenApi();

app.MapHealthChecks("/health");
app.MapDepiMetrics();
app.MapReportEndpoints();

app.Run();
