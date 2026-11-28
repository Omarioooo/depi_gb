using KeycloakAuthService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KeycloakAuthService.API.Extensions;

public static class DatabaseExtension
{
    /// <summary>
    /// Registers the auth database. The connection string is resolved from the
    /// service provider so late configuration sources (for example the test host)
    /// are still taken into account.
    /// </summary>
    public static IServiceCollection AddAuthDatabase(this IServiceCollection services)
    {
        services.AddDbContext<AuthDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("AuthDb");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Connection string 'AuthDb' is not configured. " +
                    "Set the ConnectionStrings__AuthDb environment variable or use user secrets.");
            }

            options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure());
        });

        return services;
    }
}
