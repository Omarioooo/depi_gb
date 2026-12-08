namespace KeycloakAuthService.Application.DTOs;

public class UpdateUserRequest
{
    // Optional. When null or omitted, the existing email is preserved.
    public string? Email { get; set; }

    public string? FirstName { get; set; }

    public string? LastName { get; set; }
}
