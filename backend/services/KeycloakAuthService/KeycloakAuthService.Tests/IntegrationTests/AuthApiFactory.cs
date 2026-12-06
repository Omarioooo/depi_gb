using FakeItEasy;
using KeycloakAuthService.Application.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KeycloakAuthService.Tests.IntegrationTests;

public sealed class AuthApiFactory : WebApplicationFactory<Program>
{
    public IKeycloakService Keycloak { get; } = A.Fake<IKeycloakService>();

    public HttpClient CreateClientAs(Guid? keycloakId = null, params string[] roles)
    {
        var client = CreateClient();

        if (keycloakId is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-User", keycloakId.Value.ToString());
        }

        if (roles.Length > 0)
        {
            client.DefaultRequestHeaders.Add("X-Test-Roles", string.Join(',', roles));
        }

        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Keycloak:BaseUrl"] = "http://keycloak.test",
                ["Keycloak:Realm"] = "test-realm",
                ["Keycloak:ClientId"] = "test-client",
                ["Keycloak:ClientSecret"] = "test-secret",
                ["Keycloak:AdminClientId"] = "test-admin",
                ["Keycloak:AdminClientSecret"] = "test-admin-secret",
                ["Keycloak:Audience"] = "account"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Replace the real Keycloak client with a test double.
            services.RemoveAll<IKeycloakService>();
            services.AddSingleton(Keycloak);

            services
                .AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.SchemeName,
                    _ => { });
        });
    }
}
