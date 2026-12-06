using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace DepiGb.Shared;

/// <summary>Realm role names issued by Keycloak. Must match the auth service's DefaultRoles.</summary>
public static class Roles
{
    public const string Manager = "manager";
    public const string Staff = "staff";
    public const string SystemAdministrator = "system_administrator";
}

/// <summary>Authorization policy names shared by every service.</summary>
public static class Policies
{
    /// <summary>Managers only: create, update and deactivate business records.</summary>
    public const string ManageRecords = "ManageRecords";

    /// <summary>Managers and staff: read business records and perform stock operations.</summary>
    public const string OperateInventory = "OperateInventory";
}

public static class AuthExtensions
{
    private const string SectionName = "Keycloak";

    /// <summary>
    /// Validates Keycloak-issued JWTs and registers the role policies. Reads the same
    /// Keycloak:BaseUrl / Realm / Audience / Issuer settings as the auth service, so one
    /// set of environment variables configures every service. System administrators are
    /// intentionally not part of any business policy (FR-AUTH-05).
    /// </summary>
    public static IServiceCollection AddDepiAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var baseUrl = Require(section, "BaseUrl");
        var realm = Require(section, "Realm");
        var audience = Require(section, "Audience");

        var realmUrl = $"{baseUrl.TrimEnd('/')}/realms/{realm}";
        var issuer = string.IsNullOrWhiteSpace(section["Issuer"]) ? realmUrl : section["Issuer"]!.TrimEnd('/');

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = realmUrl;
                options.MetadataAddress = $"{realmUrl}/.well-known/openid-configuration";
                options.Audience = audience;
                options.RequireHttpsMetadata = false;
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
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
                        AddRealmRoles(context.Principal);
                        return Task.CompletedTask;
                    },
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        context.Response.Headers.WWWAuthenticate = "Bearer";
                        return ApiErrors.WriteAsync(
                            context.HttpContext, StatusCodes.Status401Unauthorized,
                            "unauthorized", "Authentication is required.");
                    },
                    OnForbidden = context => ApiErrors.WriteAsync(
                        context.HttpContext, StatusCodes.Status403Forbidden,
                        "forbidden", "You do not have permission to perform this operation.")
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.ManageRecords, p => p.RequireAuthenticatedUser().RequireRole(Roles.Manager))
            .AddPolicy(Policies.OperateInventory, p => p.RequireAuthenticatedUser().RequireRole(Roles.Manager, Roles.Staff));

        return services;
    }

    private static string Require(IConfigurationSection section, string key) =>
        string.IsNullOrWhiteSpace(section[key])
            ? throw new InvalidOperationException($"Keycloak:{key} is required. Set Keycloak__{key}.")
            : section[key]!;

    /// <summary>Flattens Keycloak's nested realm_access.roles claim into role claims.</summary>
    private static void AddRealmRoles(ClaimsPrincipal? principal)
    {
        if (principal?.Identity is not ClaimsIdentity identity) return;

        var raw = principal.FindFirst("realm_access")?.Value;
        if (string.IsNullOrWhiteSpace(raw)) return;

        try
        {
            using var document = JsonDocument.Parse(raw);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("roles", out var roles)
                || roles.ValueKind != JsonValueKind.Array) return;

            foreach (var role in roles.EnumerateArray())
            {
                var name = role.GetString();
                if (!string.IsNullOrWhiteSpace(name) && !identity.HasClaim(ClaimTypes.Role, name))
                    identity.AddClaim(new Claim(ClaimTypes.Role, name));
            }
        }
        catch (JsonException)
        {
            // Malformed claim: grant no roles.
        }
    }
}
