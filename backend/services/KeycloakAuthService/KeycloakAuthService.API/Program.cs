using KeycloakAuthService.API.Extensions;
using KeycloakAuthService.API.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApiServices()
    .AddAuthDatabase()
    .AddRepositories()
    .AddApplicationServices()
    .AddKeycloak(builder.Configuration)
    .AddKeycloakAuthentication();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseApiStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

