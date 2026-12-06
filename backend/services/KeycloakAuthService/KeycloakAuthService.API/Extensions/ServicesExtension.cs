using FluentValidation;
using KeycloakAuthService.Application.Services;
using KeycloakAuthService.Application.Validators;

namespace KeycloakAuthService.API.Extensions;

public static class ServicesExtension
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();

        services.AddScoped<UserService>();
        services.AddScoped<AuthenticationService>();
        services.AddScoped<RoleService>();

        return services;
    }
}
