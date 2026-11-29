namespace KeycloakAuthService.Application.DTOs;

public class MeResponse
{
    public Guid Id { get; set; }
    public Guid KeycloakId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
}
