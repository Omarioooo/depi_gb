// Product service entry point (touched once to exercise the CI pipeline end to end).
using DepiGb.Shared;
using Microsoft.EntityFrameworkCore;
using Product;
using Product.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddDepiAuth(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddScoped<CreateProductService>();
builder.Services.AddScoped<ListProductsService>();
builder.Services.AddScoped<GetProductService>();
builder.Services.AddScoped<UpdateProductService>();
builder.Services.AddScoped<DeactivateProductService>();

var connectionString = builder.Configuration.GetConnectionString("Products")
    ?? builder.Configuration["PRODUCT_DB_CONNECTION"];

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Configure ConnectionStrings:Products or PRODUCT_DB_CONNECTION for the Product service.");
}

builder.Services.AddDbContext<ProductDbContext>(options => options.UseNpgsql(connectionString));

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
app.MapProductEndpoints();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
    await db.Database.MigrateAsync();
}

app.Run();
