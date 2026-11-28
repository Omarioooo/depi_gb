namespace KeycloakAuthService.Application.DTOs;

public class PagedUsersResult
{
    public int Page { get; init; }
    public int PageSize { get; init; }
    public IReadOnlyList<UserResponse> Items { get; init; } = Array.Empty<UserResponse>();
    public int TotalCount { get; init; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
