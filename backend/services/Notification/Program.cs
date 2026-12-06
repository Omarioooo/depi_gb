using System.Text.Json.Serialization;
using DepiGb.Shared;
using Microsoft.EntityFrameworkCore;
using Notification;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddDepiAuth(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AlertService>();
builder.Services.AddHostedService<EventConsumer>();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var connectionString = builder.Configuration.GetConnectionString("Notifications");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:Notifications for the Notification service.");

builder.Services.AddDbContext<NotificationDbContext>(options => options.UseNpgsql(connectionString));

var app = builder.Build();

app.UseDepiObservability();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment()) app.MapOpenApi();

app.MapHealthChecks("/health");
app.MapDepiMetrics();
app.MapAlertEndpoints();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
    await db.Database.MigrateAsync();
    EventConsumer.ActiveAlerts.Set(await db.Alerts.CountAsync(a => a.Status == AlertStatus.Active));
}

app.Run();
