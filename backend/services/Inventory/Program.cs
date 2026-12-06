using Inventory;
using Inventory.Services;
using DepiGb.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddDepiAuth(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient<ProductClient>(client =>
{
    var productUrl = builder.Configuration["Services:Product"]
        ?? throw new InvalidOperationException("Configure Services:Product (Services__Product) for the Inventory service.");
    client.BaseAddress = new Uri(productUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(5);
});

if (string.IsNullOrWhiteSpace(builder.Configuration["RabbitMq:Host"]))
    throw new InvalidOperationException("Configure RabbitMq:Host (RabbitMq__Host) for the Inventory service.");
builder.Services.AddHostedService<OutboxPublisher>();

// Send enums such as MovementType as names ("In", "TransferOut"), the same form the filters accept.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

builder.Services.AddScoped<StockService>();
builder.Services.AddScoped<LocationService>();
builder.Services.AddScoped<ListStockService>();
builder.Services.AddScoped<GetStockItemService>();
builder.Services.AddScoped<ListMovementsService>();

var connectionString = builder.Configuration.GetConnectionString("Inventory")
    ?? builder.Configuration["INVENTORY_DB_CONNECTION"];

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Configure ConnectionStrings:Inventory or INVENTORY_DB_CONNECTION for the Inventory service.");
}

builder.Services.AddDbContext<InventoryDbContext>(options => options.UseNpgsql(connectionString));

var app = builder.Build();

app.UseDepiObservability();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHealthChecks("/health");
app.MapDepiMetrics();
app.MapInventoryEndpoints();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
    await db.Database.MigrateAsync();
}

app.Run();
