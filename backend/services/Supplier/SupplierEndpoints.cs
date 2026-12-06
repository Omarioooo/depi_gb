using System.Security.Claims;
using DepiGb.Shared;

namespace Supplier;

public static class SupplierEndpoints
{
    private static readonly ApiError NotFound = new("supplier_not_found", "Supplier was not found.");

    public static RouteGroupBuilder MapSupplierEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/suppliers").WithTags("Suppliers").RequireAuthorization(Policies.OperateInventory);

        group.MapPost("/", async (SupplierRequest request, SupplierService service, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (SupplierService.Validate(request) is { } error) return Results.BadRequest(error);
            var supplier = await service.CreateAsync(request, user.Identity?.Name, ct);
            return Results.Created($"/api/suppliers/{supplier.Id}", supplier);
        }).RequireAuthorization(Policies.ManageRecords).Produces<SupplierItem>(201);

        group.MapGet("/", async (
            SupplierService service, int? page, int? pageSize, string? search, bool? isActive, Guid? productId, CancellationToken ct) =>
        {
            var currentPage = page ?? 1;
            var size = pageSize ?? 20;
            if (currentPage < 1 || size < 1 || size > 100)
                return Results.BadRequest(new ApiError("invalid_pagination", "Page must be positive and pageSize must be between 1 and 100."));
            return Results.Ok(await service.ListAsync(currentPage, size, search, isActive, productId, ct));
        }).Produces<SupplierListResponse>();

        group.MapGet("/{id:guid}", async (Guid id, SupplierService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } supplier ? Results.Ok(supplier) : Results.NotFound(NotFound))
            .Produces<SupplierItem>();

        group.MapPut("/{id:guid}", async (Guid id, SupplierRequest request, SupplierService service, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (SupplierService.Validate(request) is { } error) return Results.BadRequest(error);
            return await service.UpdateAsync(id, request, user.Identity?.Name, ct) is { } supplier
                ? Results.Ok(supplier)
                : Results.NotFound(NotFound);
        }).RequireAuthorization(Policies.ManageRecords).Produces<SupplierItem>();

        group.MapDelete("/{id:guid}", async (Guid id, SupplierService service, ClaimsPrincipal user, CancellationToken ct) =>
            await service.DeactivateAsync(id, user.Identity?.Name, ct) ? Results.NoContent() : Results.NotFound(NotFound))
            .RequireAuthorization(Policies.ManageRecords).Produces(204);

        group.MapGet("/{id:guid}/products", async (Guid id, SupplierService service, CancellationToken ct) =>
            await service.ListProductIdsAsync(id, ct) is { } productIds ? Results.Ok(productIds) : Results.NotFound(NotFound))
            .Produces<List<Guid>>();

        group.MapPut("/{id:guid}/products/{productId:guid}", async (Guid id, Guid productId, SupplierService service, CancellationToken ct) =>
            await service.LinkProductAsync(id, productId, ct) switch
            {
                LinkResult.SupplierNotFound => Results.NotFound(NotFound),
                LinkResult.SupplierInactive => Results.Conflict(new ApiError("supplier_inactive", "Inactive suppliers cannot get new products.")),
                _ => Results.NoContent()
            }).RequireAuthorization(Policies.ManageRecords).Produces(204);

        group.MapDelete("/{id:guid}/products/{productId:guid}", async (Guid id, Guid productId, SupplierService service, CancellationToken ct) =>
            await service.UnlinkProductAsync(id, productId, ct) ? Results.NoContent() : Results.NotFound(NotFound))
            .RequireAuthorization(Policies.ManageRecords).Produces(204);

        return group;
    }
}
