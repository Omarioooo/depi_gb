using KeycloakAuthService.Application.Common;
using KeycloakAuthService.Application.DTOs;
using KeycloakAuthService.Application.Interfaces;
using KeycloakAuthService.Application.Models;

namespace KeycloakAuthService.Application.Services;

public class RoleService
{
    private readonly IKeycloakService _keycloak;

    public RoleService(IKeycloakService keycloak)
    {
        _keycloak = keycloak;
    }

    public async Task<RoleResponse> CreateAsync(
        CreateRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        var role = await _keycloak.CreateRoleAsync(
            request.Name.Trim(),
            request.Description,
            cancellationToken);

        return Map(role);
    }

    public async Task<IReadOnlyList<RoleResponse>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var roles = await _keycloak.GetRolesAsync(cancellationToken);

        return roles.Select(Map).ToList();
    }

    public async Task<RoleResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var role = await _keycloak.GetRoleByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Role not found.");

        return Map(role);
    }

    public async Task<RoleResponse> UpdateAsync(
        Guid id,
        UpdateRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        var role = await _keycloak.UpdateRoleAsync(
            id,
            request.Name.Trim(),
            request.Description,
            cancellationToken);

        return Map(role);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        => _keycloak.DeleteRoleAsync(id, cancellationToken);

    public Task<IReadOnlyList<string>> GetUserRolesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => _keycloak.GetUserRolesAsync(userId, cancellationToken);

    public Task AssignAsync(
        Guid userId,
        string roleName,
        CancellationToken cancellationToken = default)
        => _keycloak.AssignRealmRoleAsync(userId, roleName, cancellationToken);

    public Task RemoveAsync(
        Guid userId,
        string roleName,
        CancellationToken cancellationToken = default)
        => _keycloak.RemoveRealmRoleAsync(userId, roleName, cancellationToken);

    private static RoleResponse Map(KeycloakRole role) => new()
    {
        Id = role.Id,
        Name = role.Name,
        Description = role.Description
    };
}
