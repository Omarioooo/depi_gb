using System.Security.Claims;
using KeycloakAuthService.API.Auth;
using KeycloakAuthService.API.Middleware;
using KeycloakAuthService.Application.Interfaces;
using KeycloakAuthService.Application.Results;
using KeycloakAuthService.Infrastructure.Keycloak;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace KeycloakAuthService.API.Extensions;

public static class KeycloakExtension
{
    /// <summary>
    /// Registers the Keycloak options, the HTTP client, the admin token cache and
    /// the Keycloak-backed service used by the application layer.
    /// </summary>
    public static IServiceCollection AddKeycloak(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection(KeycloakOptions.SectionName);

        services
            .AddOptions<KeycloakOptions>()
            .Bind(section)
            .Validate(options => !string.IsNullOrWhiteSpace(options.BaseUrl),
                "Keycloak:BaseUrl is required. Set Keycloak__BaseUrl (for example http://localhost:8180).")
            .Validate(options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
                "Keycloak:BaseUrl must be an absolute URL.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Realm),
                "Keycloak:Realm is required. Set Keycloak__Realm.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ClientId),
                "Keycloak:ClientId is required. Set Keycloak__ClientId.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ClientSecret),
                "Keycloak:ClientSecret is required. Set Keycloak__ClientSecret or a user secret.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.AdminClientId),
                "Keycloak:AdminClientId is required. Set Keycloak__AdminClientId.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.AdminClientSecret),
                "Keycloak:AdminClientSecret is required. Set Keycloak__AdminClientSecret or a user secret.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Audience),
                "Keycloak:Audience is required. Set Keycloak__Audience.")
            .Validate(options => options.AdminTokenRefreshMarginSeconds >= 0,
                "Keycloak:AdminTokenRefreshMarginSeconds must be zero or greater.")
            .ValidateOnStart();

        services.AddHttpClient(KeycloakHttpClient.Name);
        services.AddSingleton<IKeycloakAdminTokenProvider, KeycloakAdminTokenProvider>();
        services.AddScoped<IKeycloakService, KeycloakService>();

        return services;
    }

    /// <summary>
    /// Configures JWT bearer validation against the Keycloak realm and flattens
    /// realm roles so role-based authorization works out of the box.
    /// </summary>
    public static IServiceCollection AddKeycloakAuthentication(
        this IServiceCollection services)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<KeycloakOptions>>((options, keycloakOptions) =>
            {
                var keycloak = keycloakOptions.Value;

                options.Authority = keycloak.RealmBaseUrl;
                options.MetadataAddress =
                    $"{keycloak.RealmBaseUrl}/.well-known/openid-configuration";
                options.Audience = keycloak.Audience;
                options.RequireHttpsMetadata = false;
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = keycloak.EffectiveIssuer,
                    ValidateAudience = true,
                    ValidAudience = keycloak.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "preferred_username",
                    RoleClaimType = ClaimTypes.Role
                };

                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        KeycloakClaims.AddRealmRoles(context.Principal);
                        return Task.CompletedTask;
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();

                        await ApiResponseWriter.WriteAsync(
                            context.HttpContext,
                            StatusCodes.Status401Unauthorized,
                            ApiResponse<object>.Unauthorized("Authentication is required."),
                            context.HttpContext.RequestAborted);
                    },
                    OnForbidden = context => ApiResponseWriter.WriteAsync(
                        context.HttpContext,
                        StatusCodes.Status403Forbidden,
                        ApiResponse<object>.Forbidden(
                            "You do not have permission to access this resource."),
                        context.HttpContext.RequestAborted)
                };
            });

        services.AddAuthorization();

        return services;
    }
}
