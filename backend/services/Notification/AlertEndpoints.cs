using System.Security.Claims;
using DepiGb.Shared;

namespace Notification;

public static class AlertEndpoints
{
    public static RouteGroupBuilder MapAlertEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/alerts").WithTags("Alerts").RequireAuthorization(Policies.OperateInventory);

        group.MapGet("/", async (
            AlertService service, int? page, int? pageSize, string? status, string? location, Guid? productId, CancellationToken ct) =>
        {
            var currentPage = page ?? 1;
            var size = pageSize ?? 20;
            if (currentPage < 1 || size < 1 || size > 100)
                return Results.BadRequest(new ApiError("invalid_pagination", "Page must be positive and pageSize must be between 1 and 100."));

            AlertStatus? parsed = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<AlertStatus>(status.Trim(), ignoreCase: true, out var value) || !Enum.IsDefined(value))
                    return Results.BadRequest(new ApiError("invalid_status", "status must be one of: Active, Acknowledged, Resolved."));
                parsed = value;
            }

            return Results.Ok(await service.ListAsync(currentPage, size, parsed, location, productId, ct));
        }).WithName("ListAlerts").Produces<AlertListResponse>();

        group.MapPost("/{id:guid}/acknowledge", async (Guid id, AlertService service, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var (alert, error) = await service.AcknowledgeAsync(id, user.Identity?.Name, ct);
            if (error is not null) return Results.Conflict(error);
            if (alert is null) return Results.NotFound(new ApiError("alert_not_found", "Alert was not found."));
            EventConsumer.ActiveAlerts.Set(await service.CountActiveAsync(ct));
            return Results.Ok(alert);
        }).WithName("AcknowledgeAlert").Produces<Alert>();

        return group;
    }
}
