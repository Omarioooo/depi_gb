using DepiGb.Shared;
using Microsoft.EntityFrameworkCore;
using Supplier;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddDepiAuth(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddScoped<SupplierService>();

var connectionString = builder.Configuration.GetConnectionString("Suppliers");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:Suppliers for the Supplier service.");

builder.Services.AddDbContext<SupplierDbContext>(options => options.UseNpgsql(connectionString));

var app = builder.Build();

app.UseDepiObservability();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment()) app.MapOpenApi();

app.MapHealthChecks("/health");
app.MapDepiMetrics();
app.MapSupplierEndpoints();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<SupplierDbContext>().Database.MigrateAsync();
}

app.Run();
