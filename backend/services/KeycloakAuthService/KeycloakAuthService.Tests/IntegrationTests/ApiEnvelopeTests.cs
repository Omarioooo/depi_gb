using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FakeItEasy;
using KeycloakAuthService.Application.DTOs;
using KeycloakAuthService.Application.Models;
using KeycloakAuthService.Application.Results;
using KeycloakAuthService.Domain.Common;

namespace KeycloakAuthService.Tests.IntegrationTests;

public class ApiEnvelopeTests
{
    [Fact]
    public async Task Register_returns_created_envelope()
    {
        using var factory = new AuthApiFactory();
        A.CallTo(() => factory.Keycloak.CreateUserAsync(
                "new.user", "new@example.com", "Password_123!", "New", "User", A<CancellationToken>._))
            .Returns(Guid.NewGuid());

        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "new.user",
            email = "new@example.com",
            password = "Password_123!",
            firstName = "New",
            lastName = "User"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<UserResponse>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal(201, payload.StatusCode);
        Assert.Empty(payload.Errors);
        Assert.Equal("new.user", payload.Data!.Username);
    }

    [Fact]
    public async Task Register_with_invalid_body_returns_validation_envelope()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new { });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.Equal(422, payload.StatusCode);
        Assert.NotEmpty(payload.Errors);
    }

    [Fact]
    public async Task Register_trims_username_before_calling_keycloak()
    {
        using var factory = new AuthApiFactory();
        A.CallTo(() => factory.Keycloak.CreateUserAsync(
                "new.user", "new@example.com", "Password_123!", null, null, A<CancellationToken>._))
            .Returns(Guid.NewGuid());

        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "  new.user  ",
            email = "new@example.com",
            password = "Password_123!"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<UserResponse>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal("new.user", payload.Data!.Username);

        A.CallTo(() => factory.Keycloak.CreateUserAsync(
                "new.user", "new@example.com", "Password_123!", null, null, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task Register_rejects_whitespace_only_username()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "   ",
            email = "new@example.com",
            password = "Password_123!"
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.Equal(422, payload.StatusCode);
        Assert.NotEmpty(payload.Errors);

        A.CallTo(() => factory.Keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Fact]
    public async Task Register_rejects_username_shorter_than_minimum_after_trimming()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "  ab  ",
            email = "new@example.com",
            password = "Password_123!"
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.Equal(422, payload.StatusCode);
        Assert.Contains(payload.Errors, error => error.Contains("Username"));

        A.CallTo(() => factory.Keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Fact]
    public async Task Admin_endpoint_without_token_returns_401_envelope()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.Equal(401, payload.StatusCode);
    }

    [Fact]
    public async Task Admin_endpoint_without_admin_role_returns_403_envelope()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.Staff);

        var response = await client.GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.Equal(403, payload.StatusCode);
    }

    [Fact]
    public async Task Admin_endpoint_with_admin_role_returns_users_with_pagination_meta()
    {
        using var factory = new AuthApiFactory();
        var users = new List<KeycloakUser> { NewUser("jane") };
        A.CallTo(() => factory.Keycloak.GetUsersAsync(0, 1, A<CancellationToken>._))
            .Returns(Task.FromResult<(IReadOnlyList<KeycloakUser> Items, int TotalCount)>(
                (users, 2)));

        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.GetAsync("/api/admin/users?page=1&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonObject>();

        Assert.NotNull(payload);
        Assert.True(payload!["success"]!.GetValue<bool>());
        Assert.Equal(200, payload["statusCode"]!.GetValue<int>());
        Assert.Single(payload["data"]!.AsArray());

        var meta = payload["meta"]!;
        Assert.Equal(1, meta["page"]!.GetValue<int>());
        Assert.Equal(1, meta["pageSize"]!.GetValue<int>());
        Assert.Equal(2, meta["totalCount"]!.GetValue<int>());
        Assert.Equal(2, meta["totalPages"]!.GetValue<int>());
    }

    [Fact]
    public async Task Me_returns_the_keycloak_profile_and_roles_for_the_token_subject()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        A.CallTo(() => factory.Keycloak.GetUserAsync(user.Id, A<CancellationToken>._))
            .Returns(user);
        A.CallTo(() => factory.Keycloak.GetUserRolesAsync(user.Id, A<CancellationToken>._))
            .Returns(new List<string> { DefaultRoles.Staff });

        var client = factory.CreateClientAs(user.Id);

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<MeResponse>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal(user.Id, payload.Data!.Id);
        Assert.Equal("jane", payload.Data.Username);
        Assert.Contains(DefaultRoles.Staff, payload.Data.Roles);
    }

    [Fact]
    public async Task Unknown_route_returns_404_envelope()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.Equal(404, payload.StatusCode);
    }

    [Fact]
    public async Task Logout_returns_ok_envelope_with_null_data()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClientAs(Guid.NewGuid());

        var response = await client.PostAsJsonAsync(
            "/api/auth/logout", new { refreshToken = "token" });

        await AssertOkNullDataEnvelopeAsync(response, "Logout");
    }

    [Fact]
    public async Task Change_password_returns_ok_envelope_with_null_data()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        await factory.SeedUserAsync(user);
        A.CallTo(() => factory.Keycloak.VerifyPasswordAsync(
                user.Username, A<string>._, A<CancellationToken>._))
            .Returns(true);

        var client = factory.CreateClientAs(user.KeycloakId);

        var response = await client.PutAsJsonAsync(
            "/api/password/change",
            new { currentPassword = "old-password", newPassword = "new-password" });

        await AssertOkNullDataEnvelopeAsync(response, "Password");
    }

    [Fact]
    public async Task Delete_user_returns_ok_envelope_with_null_data()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        await factory.SeedUserAsync(user);
        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.DeleteAsync($"/api/admin/users/{user.Id}");

        await AssertOkNullDataEnvelopeAsync(response, "User");
    }

    [Fact]
    public async Task Delete_role_returns_ok_envelope_with_null_data()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.DeleteAsync($"/api/roles/{Guid.NewGuid()}");

        await AssertOkNullDataEnvelopeAsync(response, "Role");
    }

    [Fact]
    public async Task Remove_user_role_returns_ok_envelope_with_null_data()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        await factory.SeedUserAsync(user);
        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.DeleteAsync($"/api/users/{user.Id}/roles/staff");

        await AssertOkNullDataEnvelopeAsync(response, "Role");
    }

    private static async Task AssertOkNullDataEnvelopeAsync(
        HttpResponseMessage response, string expectedMessagePrefix)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal(200, payload.StatusCode);
        Assert.Null(payload.Data);
        Assert.Empty(payload.Errors);
        Assert.False(string.IsNullOrWhiteSpace(payload.Message));
        Assert.StartsWith(expectedMessagePrefix, payload.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_with_staff_role_assigns_staff()
    {
        using var factory = new AuthApiFactory();
        var keycloakId = Guid.NewGuid();
        A.CallTo(() => factory.Keycloak.CreateUserAsync(
                "new.user", "new@example.com", "Password_123!", null, null, A<CancellationToken>._))
            .Returns(keycloakId);

        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register?role=staff", new
        {
            username = "new.user",
            email = "new@example.com",
            password = "Password_123!"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        A.CallTo(() => factory.Keycloak.AssignRealmRoleAsync(
                keycloakId, DefaultRoles.Staff, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Theory]
    [InlineData(DefaultRoles.Manager)]
    [InlineData(DefaultRoles.SystemAdministrator)]
    public async Task Register_with_privileged_role_returns_403_envelope(string role)
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync($"/api/auth/register?role={role}", new
        {
            username = "new.user",
            email = "new@example.com",
            password = "Password_123!"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.Equal(403, payload.StatusCode);

        A.CallTo(() => factory.Keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Fact]
    public async Task Register_with_unknown_role_returns_400_envelope()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register?role=owner", new
        {
            username = "new.user",
            email = "new@example.com",
            password = "Password_123!"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.Equal(400, payload.StatusCode);

        A.CallTo(() => factory.Keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Fact]
    public async Task UpdateUser_ignores_username_in_body_and_preserves_it()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        var updated = user with
        {
            Email = "jane.updated@example.com",
            FirstName = "Janet",
            LastName = "Smith"
        };
        A.CallTo(() => factory.Keycloak.GetUserAsync(user.Id, A<CancellationToken>._))
            .ReturnsNextFromSequence(user, updated);

        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.PutAsJsonAsync($"/api/admin/users/{user.Id}", new
        {
            username = "hacked",
            email = "jane.updated@example.com",
            firstName = "Janet",
            lastName = "Smith"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<UserResponse>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal("jane", payload.Data!.Username);
        Assert.Equal("jane.updated@example.com", payload.Data.Email);
        Assert.Equal("Janet", payload.Data.FirstName);
        Assert.Equal("Smith", payload.Data.LastName);

        A.CallTo(() => factory.Keycloak.UpdateUserAsync(
                user.Id, "jane.updated@example.com", "Janet", "Smith", A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();

        var stored = await client.GetFromJsonAsync<ApiResponse<UserResponse>>(
            $"/api/admin/users/{user.Id}",
            JsonSerializerOptions.Web);

        Assert.NotNull(stored);
        Assert.Equal("jane", stored!.Data!.Username);
        Assert.Equal("jane.updated@example.com", stored.Data.Email);
    }

    [Fact]
    public async Task UpdateUser_with_invalid_email_returns_422()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        A.CallTo(() => factory.Keycloak.GetUserAsync(user.Id, A<CancellationToken>._))
            .Returns(user);

        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.PutAsJsonAsync($"/api/admin/users/{user.Id}", new
        {
            email = "not-an-email"
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        A.CallTo(() => factory.Keycloak.UpdateUserAsync(
                A<Guid>._, A<string?>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .MustNotHaveHappened();

        var stored = await client.GetFromJsonAsync<ApiResponse<UserResponse>>(
            $"/api/admin/users/{user.Id}",
            JsonSerializerOptions.Web);

        Assert.NotNull(stored);
        Assert.Equal("jane@example.com", stored!.Data!.Email);
    }

    [Fact]
    public async Task UpdateUser_without_email_preserves_email_and_updates_names()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        var updated = user with { FirstName = "Janet", LastName = "Smith" };
        A.CallTo(() => factory.Keycloak.GetUserAsync(user.Id, A<CancellationToken>._))
            .ReturnsNextFromSequence(user, updated);

        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.PutAsJsonAsync($"/api/admin/users/{user.Id}", new
        {
            firstName = "Janet",
            lastName = "Smith"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<UserResponse>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal("jane", payload.Data!.Username);
        Assert.Equal("jane@example.com", payload.Data.Email);
        Assert.Equal("Janet", payload.Data.FirstName);
        Assert.Equal("Smith", payload.Data.LastName);

        A.CallTo(() => factory.Keycloak.UpdateUserAsync(
                user.Id, null, "Janet", "Smith", A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();

        var stored = await client.GetFromJsonAsync<ApiResponse<UserResponse>>(
            $"/api/admin/users/{user.Id}",
            JsonSerializerOptions.Web);

        Assert.NotNull(stored);
        Assert.Equal("jane@example.com", stored!.Data!.Email);
        Assert.Equal("Janet", stored.Data.FirstName);
    }

    [Fact]
    public async Task UpdateUser_with_null_email_preserves_email()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        var updated = user with { FirstName = "Janet" };
        A.CallTo(() => factory.Keycloak.GetUserAsync(user.Id, A<CancellationToken>._))
            .ReturnsNextFromSequence(user, updated);

        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.PutAsJsonAsync($"/api/admin/users/{user.Id}", new
        {
            email = (string?)null,
            firstName = "Janet"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var stored = await client.GetFromJsonAsync<ApiResponse<UserResponse>>(
            $"/api/admin/users/{user.Id}",
            JsonSerializerOptions.Web);

        Assert.NotNull(stored);
        Assert.Equal("jane@example.com", stored!.Data!.Email);
        Assert.Equal("Janet", stored.Data.FirstName);

        A.CallTo(() => factory.Keycloak.UpdateUserAsync(
                user.Id, null, "Janet", null, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task UpdateUser_with_empty_email_returns_422_and_preserves_email()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        A.CallTo(() => factory.Keycloak.GetUserAsync(user.Id, A<CancellationToken>._))
            .Returns(user);

        var client = factory.CreateClientAs(Guid.NewGuid(), DefaultRoles.SystemAdministrator);

        var response = await client.PutAsJsonAsync($"/api/admin/users/{user.Id}", new
        {
            email = ""
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        A.CallTo(() => factory.Keycloak.UpdateUserAsync(
                A<Guid>._, A<string?>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .MustNotHaveHappened();

        var stored = await client.GetFromJsonAsync<ApiResponse<UserResponse>>(
            $"/api/admin/users/{user.Id}",
            JsonSerializerOptions.Web);

        Assert.NotNull(stored);
        Assert.Equal("jane@example.com", stored!.Data!.Email);
    }

    [Fact]
    public async Task Logout_returns_ok_envelope()
    {
        using var factory = new AuthApiFactory();
        var client = factory.CreateClientAs(Guid.NewGuid());

        var response = await client.PostAsJsonAsync(
            "/api/auth/logout",
            new { refreshToken = "refresh-token" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal(200, payload.StatusCode);
        Assert.Equal("Logout successful.", payload.Message);
        Assert.Null(payload.Data);

        A.CallTo(() => factory.Keycloak.LogoutAsync("refresh-token", A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task ChangePassword_returns_ok_envelope()
    {
        using var factory = new AuthApiFactory();
        var user = NewUser("jane");
        A.CallTo(() => factory.Keycloak.GetUserAsync(user.Id, A<CancellationToken>._))
            .Returns(user);
        A.CallTo(() => factory.Keycloak.VerifyPasswordAsync(
                user.Username, "Old_Password1!", A<CancellationToken>._))
            .Returns(true);

        var client = factory.CreateClientAs(user.Id);

        var response = await client.PutAsJsonAsync("/api/password/change", new
        {
            currentPassword = "Old_Password1!",
            newPassword = "New_Password1!"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal(200, payload.StatusCode);
        Assert.Equal("Password changed successfully.", payload.Message);
        Assert.Null(payload.Data);

        A.CallTo(() => factory.Keycloak.ChangePasswordAsync(
                user.Id, "New_Password1!", A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeleteUser_returns_ok_envelope()
    {
        using var factory = new AuthApiFactory();
        var userId = Guid.NewGuid();
        var client = factory.CreateClientAs(Guid.NewGuid());

        var response = await client.DeleteAsync($"/api/admin/users/{userId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal(200, payload.StatusCode);
        Assert.Equal("User deleted successfully.", payload.Message);
        Assert.Null(payload.Data);

        A.CallTo(() => factory.Keycloak.DeleteUserAsync(userId, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeleteRole_returns_ok_envelope()
    {
        using var factory = new AuthApiFactory();
        var roleId = Guid.NewGuid();
        var client = factory.CreateClientAs(Guid.NewGuid());

        var response = await client.DeleteAsync($"/api/roles/{roleId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal(200, payload.StatusCode);
        Assert.Equal("Role deleted successfully.", payload.Message);
        Assert.Null(payload.Data);

        A.CallTo(() => factory.Keycloak.DeleteRoleAsync(roleId, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task RemoveUserRole_returns_ok_envelope()
    {
        using var factory = new AuthApiFactory();
        var userId = Guid.NewGuid();
        var client = factory.CreateClientAs(Guid.NewGuid());

        var response = await client.DeleteAsync($"/api/users/{userId}/roles/staff");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
            JsonSerializerOptions.Web);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Equal(200, payload.StatusCode);
        Assert.Equal("Role removed successfully.", payload.Message);
        Assert.Null(payload.Data);

        A.CallTo(() => factory.Keycloak.RemoveRealmRoleAsync(
                userId, DefaultRoles.Staff, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    private static KeycloakUser NewUser(string username) => new(
        Guid.NewGuid(),
        username,
        $"{username}@example.com",
        username,
        "Doe",
        Enabled: true);
}
