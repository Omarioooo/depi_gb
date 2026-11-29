using KeycloakAuthService.Application.Common;
using KeycloakAuthService.Application.DTOs;
using KeycloakAuthService.Application.Interfaces;
using KeycloakAuthService.Domain.Common;
using KeycloakAuthService.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace KeycloakAuthService.Application.Services;

public class UserService
{
    private const int DefaultPageSize = 10;
    private const int MaxPageSize = 100;

    private readonly IUserRepository _users;
    private readonly IKeycloakService _keycloak;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IUserRepository users,
        IKeycloakService keycloak,
        ILogger<UserService> logger)
    {
        _users = users;
        _keycloak = keycloak;
        _logger = logger;
    }

    public async Task<UserResponse> RegisterAsync(
        RegisterRequest request,
        string? requestedRole = null,
        CancellationToken cancellationToken = default)
    {
        var role = ResolveRegistrationRole(requestedRole);

        var username = request.Username.Trim();
        var email = request.Email.Trim();
        
        if (await _users.UsernameExistsAsync(username, cancellationToken))
        {
            throw new ConflictException("Username is already taken.");
        }

        if (await _users.EmailExistsAsync(email, cancellationToken))
        {
            throw new ConflictException("Email is already registered.");
        }
        
        var keycloakId = await _keycloak.CreateUserAsync(
            username,
            email,
            request.Password,
            cancellationToken);

        try
        {
            Console.WriteLine("Start assign user to role with keycloak");
            await _keycloak.AssignRealmRoleAsync(keycloakId, role, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await RollbackKeycloakUserAsync(keycloakId, "assign the role", cancellationToken);

            throw new KeycloakException(
                "The role could not be assigned, so the registration was cancelled. " +
                "Please contact an administrator.",
                exception);
        }

        var user = new User
        {
            KeycloakId = keycloakId,
            Username = username,
            Email = email,
            FirstName = request.FirstName?.Trim() ?? string.Empty,
            LastName = request.LastName?.Trim() ?? string.Empty
        };

        try
        {
            _users.Add(user);
            await _users.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await RollbackKeycloakUserAsync(keycloakId, "save the local user", cancellationToken);

            throw new AppException(
                "The user could not be created. Please try again.",
                500,
                exception);
        }

        return UserResponse.From(user);
    }

    public async Task<PagedUsersResult> GetPagedAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);

        var (items, totalCount) = await _users.GetPagedAsync(page, pageSize, cancellationToken);

        return new PagedUsersResult
        {
            Page = page,
            PageSize = pageSize,
            Items = items.Select(UserResponse.From).ToList(),
            TotalCount = totalCount
        };
    }

    public async Task<UserResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        return UserResponse.From(user);
    }

    public async Task<UserResponse> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        var email = string.IsNullOrWhiteSpace(request.Email)
            ? null
            : request.Email.Trim();

        if (email is not null &&
            await _users.EmailExistsForOtherUserAsync(email, id, cancellationToken))
        {
            throw new ConflictException("Email is already registered.");
        }

        if (email is not null)
        {
            await _keycloak.UpdateUserAsync(user.KeycloakId, email, cancellationToken);

            user.Email = email;
        }

        user.FirstName = request.FirstName?.Trim() ?? string.Empty;
        user.LastName = request.LastName?.Trim() ?? string.Empty;

        await _users.SaveChangesAsync(cancellationToken);

        return UserResponse.From(user);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        // Delete in Keycloak first: a local user without a Keycloak account cannot log in.
        await _keycloak.DeleteUserAsync(user.KeycloakId, cancellationToken);

        _users.Remove(user);
        await _users.SaveChangesAsync(cancellationToken);
    }

    private async Task RollbackKeycloakUserAsync(
        Guid keycloakId,
        string failedStep,
        CancellationToken cancellationToken)
    {
        try
        {
            await _keycloak.DeleteUserAsync(keycloakId, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Could not delete Keycloak user {KeycloakId} after failing to {FailedStep}. " +
                "The Keycloak user must be removed manually.",
                keycloakId,
                failedStep);
        }
    }

    /// <summary>
    /// Resolves the role for a public registration. Only <c>staff</c> may be
    /// assigned here; privileged roles need a separate, authorized flow.
    /// </summary>
    private static string ResolveRegistrationRole(string? requestedRole)
    {
        var role = requestedRole?.Trim();

        if (string.IsNullOrEmpty(role))
        {
            return DefaultRoles.Staff;
        }

        if (role is DefaultRoles.Manager or DefaultRoles.SystemAdministrator)
        {
            throw new ForbiddenException(
                $"Assigning the '{role}' role is not allowed during public registration.");
        }

        if (role != DefaultRoles.Staff)
        {
            throw new BadRequestException(
                $"Role '{role}' is not supported. Allowed values: " +
                string.Join(", ", DefaultRoles.All.OrderBy(name => name)));
        }

        return role;
    }
}
