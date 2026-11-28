namespace KeycloakAuthService.Domain.Common;

public static class DefaultRoles
{
    public const string Manager = "manager";
    public const string Staff = "staff";
    public const string SystemAdministrator = "system_administrator";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Manager,
        Staff,
        SystemAdministrator
    };
}
