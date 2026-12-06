using KeycloakAuthService.Application.Common;
using KeycloakAuthService.Application.DTOs;
using KeycloakAuthService.Application.Interfaces;
using KeycloakAuthService.Application.Models;
using KeycloakAuthService.Domain.Common;
using Microsoft.Extensions.Logging;

namespace KeycloakAuthService.Application.Services;

public class UserService
{
    private const int DefaultPageSize = 10;
    private const int MaxPageSize = 100;

    private readonly IKeycloakService _keycloak;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IKeycloakService keycloak,
        ILogger<UserService> logger)
    {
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
        var firstName = request.FirstName?.Trim();
        var lastName = request.LastName?.Trim();

        var keycloakId = await _keycloak.CreateUserAsync(
            username,
            email,
            request.Password,
            firstName,
            lastName,
            cancellationToken);

        try
        {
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

        return UserResponse.From(new KeycloakUser(
            keycloakId,
            username,
            email,
            firstName ?? string.Empty,
            lastName ?? string.Empty,
            Enabled: true));
    }

    public async Task<PagedUsersResult> GetPagedAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);

        var first = (page - 1) * pageSize;

        var (items, totalCount) = await _keycloak.GetUsersAsync(
            first,
            pageSize,
            cancellationToken);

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
        var user = await _keycloak.GetUserAsync(id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        return UserResponse.From(user);
    }

    public async Task<UserResponse> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _keycloak.GetUserAsync(id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        var email = string.IsNullOrWhiteSpace(request.Email)
            ? null
            : request.Email.Trim();

        var firstName = request.FirstName?.Trim();
        var lastName = request.LastName?.Trim();

        await _keycloak.UpdateUserAsync(
            id,
            email,
            firstName,
            lastName,
            cancellationToken);

        return UserResponse.From(user with
        {
            Email = email ?? user.Email,
            FirstName = firstName ?? user.FirstName,
            LastName = lastName ?? user.LastName
        });
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _ = await _keycloak.GetUserAsync(id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        await _keycloak.DeleteUserAsync(id, cancellationToken);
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
