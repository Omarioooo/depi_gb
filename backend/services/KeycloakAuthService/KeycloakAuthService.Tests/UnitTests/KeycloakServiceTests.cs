using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using FakeItEasy;
using KeycloakAuthService.Application.Common;
using KeycloakAuthService.Infrastructure.Keycloak;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace KeycloakAuthService.Tests.UnitTests;

public class KeycloakServiceTests
{
    [Fact]
    public async Task UpdateUserAsync_preserves_username_and_other_fields()
    {
        var keycloakId = Guid.NewGuid();
        var handler = new RecordingKeycloakHandler(keycloakId);
        var service = CreateService(handler);

        await service.UpdateUserAsync(keycloakId, "jane.doe@example.com", null, null);

        Assert.Equal(1, handler.GetRequests);
        Assert.Equal(1, handler.PutRequests);

        var body = Assert.IsType<JsonObject>(handler.PutBody);

        // The username is never modified by an update.
        Assert.Equal("old.username", body["username"]!.GetValue<string>());
        Assert.Equal("jane.doe@example.com", body["email"]!.GetValue<string>());
        Assert.True(body["emailVerified"]!.GetValue<bool>());

        // Fields owned by other operations must survive the update.
        Assert.Equal("Jane", body["firstName"]!.GetValue<string>());
        Assert.Equal("Doe", body["lastName"]!.GetValue<string>());
        Assert.True(body["enabled"]!.GetValue<bool>());

        var attributes = body["attributes"]!.AsObject();
        Assert.Equal("ops", attributes["department"]!.AsArray()[0]!.GetValue<string>());
    }

    [Fact]
    public async Task UpdateUserAsync_writes_names_when_provided()
    {
        var keycloakId = Guid.NewGuid();
        var handler = new RecordingKeycloakHandler(keycloakId);
        var service = CreateService(handler);

        await service.UpdateUserAsync(keycloakId, null, "Janet", "Smith");

        var body = Assert.IsType<JsonObject>(handler.PutBody);

        // The email and its verification flag are untouched when no email is given.
        Assert.Equal("old@example.com", body["email"]!.GetValue<string>());
        Assert.False(body["emailVerified"]!.GetValue<bool>());

        Assert.Equal("Janet", body["firstName"]!.GetValue<string>());
        Assert.Equal("Smith", body["lastName"]!.GetValue<string>());
    }

    [Fact]
    public async Task GetUserAsync_returns_null_when_not_found()
    {
        var service = CreateService(new FixedResponseHandler(HttpStatusCode.NotFound));

        var user = await service.GetUserAsync(Guid.NewGuid());

        Assert.Null(user);
    }

    [Fact]
    public async Task GetUserAsync_maps_the_keycloak_representation()
    {
        var keycloakId = Guid.NewGuid();
        var payload =
            $$"""
              {
                "id": "{{keycloakId}}",
                "username": "jane",
                "email": "jane@example.com",
                "firstName": "Jane",
                "lastName": "Doe",
                "enabled": true
              }
              """;

        var service = CreateService(new FixedResponseHandler(HttpStatusCode.OK, payload));

        var user = await service.GetUserAsync(keycloakId);

        Assert.NotNull(user);
        Assert.Equal(keycloakId, user!.Id);
        Assert.Equal("jane", user.Username);
        Assert.Equal("jane@example.com", user.Email);
        Assert.Equal("Jane", user.FirstName);
        Assert.Equal("Doe", user.LastName);
        Assert.True(user.Enabled);
    }

    [Fact]
    public async Task GetUsersAsync_returns_items_and_total_count()
    {
        var keycloakId = Guid.NewGuid();
        var service = CreateService(new UserListHandler(keycloakId));

        var (items, totalCount) = await service.GetUsersAsync(0, 2);

        Assert.Equal(2, totalCount);
        Assert.Single(items);
        Assert.Equal(keycloakId, items[0].Id);
        Assert.Equal("jane", items[0].Username);
    }

    [Fact]
    public async Task LoginAsync_reports_invalid_client_credentials()
    {
        var payload =
            """
            {
              "error": "unauthorized_client",
              "error_description": "Invalid client or Invalid client credentials"
            }
            """;
        var service = CreateService(new FixedResponseHandler(HttpStatusCode.Unauthorized, payload));

        var exception = await Assert.ThrowsAsync<KeycloakException>(
            () => service.LoginAsync("jane", "Password_123!"));

        // Client authentication failure is not a user credential failure and
        // not a disabled-grant problem.
        Assert.Contains("client credentials", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("direct access", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LoginAsync_reports_disabled_direct_access_grant()
    {
        var payload =
            """
            {
              "error": "unauthorized_client",
              "error_description": "Client not allowed for direct access grants"
            }
            """;
        var service = CreateService(new FixedResponseHandler(HttpStatusCode.BadRequest, payload));

        var exception = await Assert.ThrowsAsync<KeycloakException>(
            () => service.LoginAsync("jane", "Password_123!"));

        Assert.Contains("Direct access grant", exception.Message);
        Assert.DoesNotContain("client credentials", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LoginAsync_reports_invalid_username_or_password_on_invalid_grant()
    {
        var payload =
            """
            {
              "error": "invalid_grant",
              "error_description": "Invalid user credentials"
            }
            """;
        var service = CreateService(new FixedResponseHandler(HttpStatusCode.Unauthorized, payload));

        var exception = await Assert.ThrowsAsync<UnauthorizedException>(
            () => service.LoginAsync("jane", "wrong"));

        Assert.Equal("Invalid username or password.", exception.Message);
    }

    [Fact]
    public async Task LoginAsync_does_not_surface_raw_error_bodies()
    {
        var payload =
            """
            {
              "error": "unauthorized_client",
              "error_description": "Invalid client or Invalid client credentials",
              "access_token": "SHOULD_NOT_LEAK_TOKEN"
            }
            """;
        var service = CreateService(new FixedResponseHandler(HttpStatusCode.Unauthorized, payload));

        var exception = await Assert.ThrowsAsync<KeycloakException>(
            () => service.LoginAsync("jane", "Password_123!"));

        Assert.DoesNotContain("SHOULD_NOT_LEAK_TOKEN", exception.Message);
    }

    [Fact]
    public async Task LoginAsync_does_not_log_raw_error_bodies()
    {
        var payload =
            """
            {
              "error": "unauthorized_client",
              "error_description": "Invalid client or Invalid client credentials",
              "access_token": "SHOULD_NOT_LEAK_TOKEN",
              "refresh_token": "SHOULD_NOT_LEAK_REFRESH"
            }
            """;
        var logger = new CapturingLogger();
        var service = CreateService(new FixedResponseHandler(HttpStatusCode.Unauthorized, payload), logger);

        await Assert.ThrowsAsync<KeycloakException>(() => service.LoginAsync("jane", "Password_123!"));

        var log = string.Join("\n", logger.Messages);
        Assert.DoesNotContain("SHOULD_NOT_LEAK_TOKEN", log);
        Assert.DoesNotContain("SHOULD_NOT_LEAK_REFRESH", log);
        // Only OAuth error fields, not the raw body, are logged.
        Assert.Contains("unauthorized_client", log);
        Assert.Contains("Invalid client or Invalid client credentials", log);
    }

    private static KeycloakService CreateService(HttpMessageHandler handler)
        => CreateService(handler, NullLogger<KeycloakService>.Instance);

    private static KeycloakService CreateService(HttpMessageHandler handler, ILogger<KeycloakService> logger)
    {
        var tokenProvider = A.Fake<IKeycloakAdminTokenProvider>();
        A.CallTo(() => tokenProvider.GetAccessTokenAsync(A<CancellationToken>._))
            .Returns("test-admin-token");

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

        return new KeycloakService(
            new StubHttpClientFactory(handler),
            tokenProvider,
            options,
            logger);
    }

    private sealed class CapturingLogger : ILogger<KeycloakService>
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
        private readonly string? _body;

        public FixedResponseHandler(HttpStatusCode status, string? body = null)
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(_status);

            if (_body is not null)
            {
                response.Content = new StringContent(_body, Encoding.UTF8, "application/json");
            }

            return Task.FromResult(response);
        }
    }

    private sealed class UserListHandler : HttpMessageHandler
    {
        private readonly Guid _keycloakId;

        public UserListHandler(Guid keycloakId) => _keycloakId = keycloakId;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/users/count", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("2", Encoding.UTF8, "application/json")
                });
            }

            var users = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = _keycloakId.ToString(),
                    ["username"] = "jane",
                    ["email"] = "jane@example.com",
                    ["firstName"] = "Jane",
                    ["lastName"] = "Doe",
                    ["enabled"] = true
                }
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(users.ToJsonString(), Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class RecordingKeycloakHandler : HttpMessageHandler
    {
        private readonly Guid _keycloakId;

        public RecordingKeycloakHandler(Guid keycloakId) => _keycloakId = keycloakId;

        public JsonObject? PutBody { get; private set; }

        public int GetRequests { get; private set; }

        public int PutRequests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                GetRequests++;

                var user = new JsonObject
                {
                    ["id"] = _keycloakId.ToString(),
                    ["username"] = "old.username",
                    ["email"] = "old@example.com",
                    ["firstName"] = "Jane",
                    ["lastName"] = "Doe",
                    ["emailVerified"] = false,
                    ["enabled"] = true,
                    ["attributes"] = new JsonObject
                    {
                        ["department"] = new JsonArray("ops")
                    }
                };

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        user.ToJsonString(),
                        Encoding.UTF8,
                        "application/json")
                };
            }

            if (request.Method == HttpMethod.Put)
            {
                PutRequests++;

                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                PutBody = JsonNode.Parse(body)!.AsObject();

                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
        }
    }
}
