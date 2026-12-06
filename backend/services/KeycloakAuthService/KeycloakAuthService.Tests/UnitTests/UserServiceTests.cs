using FakeItEasy;
using KeycloakAuthService.Application.Common;
using KeycloakAuthService.Application.DTOs;
using KeycloakAuthService.Application.Interfaces;
using KeycloakAuthService.Application.Models;
using KeycloakAuthService.Application.Services;
using KeycloakAuthService.Domain.Common;
using Microsoft.Extensions.Logging;

namespace KeycloakAuthService.Tests.UnitTests;

public class UserServiceTests
{
    private readonly IKeycloakService _keycloak = A.Fake<IKeycloakService>();
    private readonly UserService _service;

    public UserServiceTests()
    {
        var logger = A.Fake<ILogger<UserService>>();
        _service = new UserService(_keycloak, logger);
    }

    [Fact]
    public async Task RegisterAsync_creates_keycloak_user_and_assigns_staff()
    {
        var keycloakId = Guid.NewGuid();
        A.CallTo(() => _keycloak.CreateUserAsync(
                "jane", "jane@example.com", "Password_123!", "Jane", "Doe", A<CancellationToken>._))
            .Returns(keycloakId);

        var result = await _service.RegisterAsync(NewRegisterRequest());

        Assert.Equal(keycloakId, result.Id);
        Assert.Equal("jane", result.Username);
        Assert.Equal("jane@example.com", result.Email);
        Assert.Equal("Jane", result.FirstName);

        A.CallTo(() => _keycloak.AssignRealmRoleAsync(
                keycloakId, DefaultRoles.Staff, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task RegisterAsync_propagates_conflict_reported_by_keycloak()
    {
        A.CallTo(() => _keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .ThrowsAsync(new ConflictException(
                "A user with the same username or email already exists."));

        await Assert.ThrowsAsync<ConflictException>(() => _service.RegisterAsync(NewRegisterRequest()));

        A.CallTo(() => _keycloak.AssignRealmRoleAsync(
                A<Guid>._, A<string>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Fact]
    public async Task RegisterAsync_deletes_keycloak_user_when_default_role_assignment_fails()
    {
        var keycloakId = Guid.NewGuid();
        A.CallTo(() => _keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .Returns(keycloakId);
        A.CallTo(() => _keycloak.AssignRealmRoleAsync(
                keycloakId, DefaultRoles.Staff, A<CancellationToken>._))
            .ThrowsAsync(new KeycloakException("Role is missing."));

        await Assert.ThrowsAsync<KeycloakException>(() => _service.RegisterAsync(NewRegisterRequest()));

        A.CallTo(() => _keycloak.DeleteUserAsync(keycloakId, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task GetPagedAsync_returns_page_metadata()
    {
        var users = new List<KeycloakUser> { NewUser("jane") };
        A.CallTo(() => _keycloak.GetUsersAsync(10, 10, A<CancellationToken>._))
            .Returns(Task.FromResult<(IReadOnlyList<KeycloakUser> Items, int TotalCount)>((users, 25)));

        var result = await _service.GetPagedAsync(2, 10);

        Assert.Equal(2, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(25, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        Assert.Single(result.Items);
    }

    [Fact]
    public async Task GetPagedAsync_clamps_invalid_paging_values()
    {
        A.CallTo(() => _keycloak.GetUsersAsync(0, 10, A<CancellationToken>._))
            .Returns(Task.FromResult<(IReadOnlyList<KeycloakUser> Items, int TotalCount)>(
                (Array.Empty<KeycloakUser>(), 0)));

        var result = await _service.GetPagedAsync(0, 0);

        Assert.Equal(1, result.Page);
        Assert.Equal(10, result.PageSize);
    }

    [Fact]
    public async Task GetByIdAsync_throws_not_found_when_user_does_not_exist()
    {
        A.CallTo(() => _keycloak.GetUserAsync(A<Guid>._, A<CancellationToken>._))
            .Returns((KeycloakUser?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateAsync_updates_keycloak_and_returns_updated_profile()
    {
        var user = NewUser("jane");
        A.CallTo(() => _keycloak.GetUserAsync(user.Id, A<CancellationToken>._)).Returns(user);

        var request = new UpdateUserRequest
        {
            Email = "jane.updated@example.com",
            FirstName = "Janet",
            LastName = "Smith"
        };

        var result = await _service.UpdateAsync(user.Id, request);

        A.CallTo(() => _keycloak.UpdateUserAsync(
                user.Id, "jane.updated@example.com", "Janet", "Smith", A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();

        Assert.Equal("jane.updated@example.com", result.Email);
        Assert.Equal("Janet", result.FirstName);
        Assert.Equal("Smith", result.LastName);
    }

    [Fact]
    public async Task UpdateAsync_never_changes_username()
    {
        var user = NewUser("jane");
        A.CallTo(() => _keycloak.GetUserAsync(user.Id, A<CancellationToken>._)).Returns(user);

        var result = await _service.UpdateAsync(user.Id, new UpdateUserRequest
        {
            Email = "jane.updated@example.com",
            FirstName = "Janet",
            LastName = "Smith"
        });

        Assert.Equal("jane", result.Username);
    }

    [Fact]
    public async Task UpdateAsync_propagates_email_conflict_reported_by_keycloak()
    {
        var user = NewUser("jane");
        A.CallTo(() => _keycloak.GetUserAsync(user.Id, A<CancellationToken>._)).Returns(user);
        A.CallTo(() => _keycloak.UpdateUserAsync(
                user.Id, "taken@example.com", A<string?>._, A<string?>._, A<CancellationToken>._))
            .ThrowsAsync(new ConflictException("A user with the same email already exists."));

        await Assert.ThrowsAsync<ConflictException>(() => _service.UpdateAsync(
            user.Id,
            new UpdateUserRequest { Email = "taken@example.com" }));
    }

    [Fact]
    public async Task UpdateAsync_without_email_preserves_email_and_updates_names()
    {
        var user = NewUser("jane");
        A.CallTo(() => _keycloak.GetUserAsync(user.Id, A<CancellationToken>._)).Returns(user);

        var request = new UpdateUserRequest
        {
            FirstName = "Janet",
            LastName = "Smith"
        };

        var result = await _service.UpdateAsync(user.Id, request);

        Assert.Equal("jane@example.com", result.Email);
        Assert.Equal("Janet", result.FirstName);
        Assert.Equal("Smith", result.LastName);

        A.CallTo(() => _keycloak.UpdateUserAsync(
                user.Id, null, "Janet", "Smith", A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task UpdateAsync_without_names_keeps_existing_names()
    {
        var user = NewUser("jane");
        A.CallTo(() => _keycloak.GetUserAsync(user.Id, A<CancellationToken>._)).Returns(user);

        var result = await _service.UpdateAsync(user.Id, new UpdateUserRequest
        {
            Email = "jane.updated@example.com"
        });

        Assert.Equal(user.FirstName, result.FirstName);
        Assert.Equal(user.LastName, result.LastName);

        A.CallTo(() => _keycloak.UpdateUserAsync(
                user.Id, "jane.updated@example.com", null, null, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateAsync_with_empty_or_whitespace_email_preserves_existing_email(
        string email)
    {
        var user = NewUser("jane");
        A.CallTo(() => _keycloak.GetUserAsync(user.Id, A<CancellationToken>._)).Returns(user);

        var request = new UpdateUserRequest
        {
            Email = email,
            FirstName = "Janet"
        };

        var result = await _service.UpdateAsync(user.Id, request);

        Assert.Equal("jane@example.com", result.Email);

        A.CallTo(() => _keycloak.UpdateUserAsync(
                user.Id, null, "Janet", null, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeleteAsync_deletes_the_keycloak_user()
    {
        var user = NewUser("jane");
        A.CallTo(() => _keycloak.GetUserAsync(user.Id, A<CancellationToken>._)).Returns(user);

        await _service.DeleteAsync(user.Id);

        A.CallTo(() => _keycloak.DeleteUserAsync(user.Id, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeleteAsync_throws_not_found_when_user_does_not_exist()
    {
        A.CallTo(() => _keycloak.GetUserAsync(A<Guid>._, A<CancellationToken>._))
            .Returns((KeycloakUser?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(Guid.NewGuid()));

        A.CallTo(() => _keycloak.DeleteUserAsync(A<Guid>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("staff")]
    [InlineData("  staff  ")]
    public async Task RegisterAsync_assigns_staff_when_role_is_omitted_or_staff(string? role)
    {
        var keycloakId = Guid.NewGuid();
        A.CallTo(() => _keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .Returns(keycloakId);

        await _service.RegisterAsync(NewRegisterRequest(), role);

        A.CallTo(() => _keycloak.AssignRealmRoleAsync(
                keycloakId, DefaultRoles.Staff, A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Theory]
    [InlineData(DefaultRoles.Manager)]
    [InlineData(DefaultRoles.SystemAdministrator)]
    public async Task RegisterAsync_rejects_privileged_roles(string role)
    {
        await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.RegisterAsync(NewRegisterRequest(), role));

        A.CallTo(() => _keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("Manager")]
    public async Task RegisterAsync_rejects_unknown_roles(string role)
    {
        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.RegisterAsync(NewRegisterRequest(), role));

        A.CallTo(() => _keycloak.CreateUserAsync(
                A<string>._, A<string>._, A<string>._, A<string?>._, A<string?>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    private static RegisterRequest NewRegisterRequest() => new()
    {
        Username = "jane",
        Email = "jane@example.com",
        Password = "Password_123!",
        FirstName = "Jane",
        LastName = "Doe"
    };

    private static KeycloakUser NewUser(string username) => new(
        Guid.NewGuid(),
        username,
        $"{username}@example.com",
        "Jane",
        "Doe",
        Enabled: true);
}
