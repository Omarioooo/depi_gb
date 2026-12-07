using KeycloakAuthService.API.Extensions;
using KeycloakAuthService.API.Middleware;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApiServices()
    .AddAuthDatabase()
    .AddRepositories()
    .AddApplicationServices()
    .AddKeycloak(builder.Configuration)
    .AddKeycloakAuthentication();

var app = builder.Build();

app.UseHttpMetrics();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseApiStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapMetrics(); // Prometheus scrape endpoint, same path as the other services

app.Run();

