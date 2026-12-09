using System.Net;
using System.Text;
using KeycloakAuthService.Application.Common;
using KeycloakAuthService.Infrastructure.Keycloak;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace KeycloakAuthService.Tests.UnitTests;

public class KeycloakAdminTokenProviderTests
{
    [Fact]
    public async Task RequestTokenAsync_maps_unauthorized_client_to_admin_credentials_error()
    {
        var provider = CreateProvider(
            HttpStatusCode.Unauthorized,
            """
            {
              "error": "unauthorized_client",
              "error_description": "Invalid client or Invalid client credentials"
            }
            """);

        var exception = await Assert.ThrowsAsync<KeycloakException>(
            () => provider.GetAccessTokenAsync());

        Assert.Contains("admin client credentials", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("could not contact Keycloak", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RequestTokenAsync_maps_invalid_client_to_admin_credentials_error()
    {
        var provider = CreateProvider(
            HttpStatusCode.BadRequest,
            """{ "error": "invalid_client", "error_description": "x" }""");

        var exception = await Assert.ThrowsAsync<KeycloakException>(
            () => provider.GetAccessTokenAsync());

        Assert.Contains("admin client credentials", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RequestTokenAsync_does_not_surface_raw_bodies()
    {
        var provider = CreateProvider(
            HttpStatusCode.Unauthorized,
            """{ "error": "unauthorized_client", "raw_marker": "SHOULD_NOT_LEAK_TOKEN" }""");

        var exception = await Assert.ThrowsAsync<KeycloakException>(
            () => provider.GetAccessTokenAsync());

        Assert.DoesNotContain("SHOULD_NOT_LEAK_TOKEN", exception.Message);
    }

    [Fact]
    public async Task RequestTokenAsync_does_not_log_raw_bodies()
    {
        var logger = new CapturingLogger();
        var provider = CreateProvider(
            HttpStatusCode.Unauthorized,
            """{ "error": "unauthorized_client", "raw_marker": "SHOULD_NOT_LEAK_TOKEN" }""",
            logger);

        await Assert.ThrowsAsync<KeycloakException>(() => provider.GetAccessTokenAsync());

        var log = string.Join("\n", logger.Messages);
        Assert.DoesNotContain("SHOULD_NOT_LEAK_TOKEN", log);
        Assert.DoesNotContain("raw_marker", log);
    }

    private static KeycloakAdminTokenProvider CreateProvider(HttpStatusCode status, string body)
        => CreateProvider(status, body, NullLogger<KeycloakAdminTokenProvider>.Instance);

    private static KeycloakAdminTokenProvider CreateProvider(
        HttpStatusCode status,
        string body,
        ILogger<KeycloakAdminTokenProvider> logger)
    {
        var options = Options.Create(new KeycloakOptions
        {
            BaseUrl = "http://keycloak.test",
            Realm = "test-realm",
            ClientId = "test-client",
            ClientSecret = "test-secret",
            AdminClientId = "test-admin",
            AdminClientSecret = "test-admin-secret",
            Audience = "test-audience"
        });

        return new KeycloakAdminTokenProvider(
            new StubHttpClientFactory(new FixedResponseHandler(status, body)),
            options,
            logger);
    }

    private sealed class CapturingLogger : ILogger<KeycloakAdminTokenProvider>
    {
        public List<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public StubHttpClientFactory(HttpMessageHandler handler)
            => _client = new HttpClient(handler);

        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class FixedResponseHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public FixedResponseHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_body, Encoding.UTF8, "application/json")
            });
        }
    }
}
