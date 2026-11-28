using KeycloakAuthService.Application.Interfaces;
using KeycloakAuthService.Infrastructure.Persistence;

namespace KeycloakAuthService.API.Extensions;

public static class ReposExtension
{
    public static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddScoped<IUserRepository, UserRepository>();

        return services;
    }
}
