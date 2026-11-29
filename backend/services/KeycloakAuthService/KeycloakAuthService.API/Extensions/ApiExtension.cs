using KeycloakAuthService.API.Middleware;
using KeycloakAuthService.API.Validation;
using KeycloakAuthService.Application.Results;
using Microsoft.AspNetCore.Mvc;

namespace KeycloakAuthService.API.Extensions;

public static class ApiExtension
{
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddControllers(options => options.Filters.Add<ValidationFilter>());

        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(entry => entry.Value?.Errors.Count > 0)
                    .SelectMany(entry => entry.Value!.Errors.Select(error =>
                        string.IsNullOrWhiteSpace(error.ErrorMessage)
                            ? $"Invalid value for '{entry.Key}'."
                            : error.ErrorMessage))
                    .ToList();

                var response = ApiResponse<object>.ValidationError(errors);

                return new ObjectResult(response) { StatusCode = response.StatusCode };
            };
        });

        services.AddOpenApi();

        return services;
    }

    /// <summary>
    /// Guarantees the shared envelope for framework-generated 404 and 405 responses.
    /// </summary>
    public static IApplicationBuilder UseApiStatusCodePages(this IApplicationBuilder app)
        => app.UseStatusCodePages(async statusCodeContext =>
        {
            var response = statusCodeContext.HttpContext.Response;

            var body = response.StatusCode switch
            {
                StatusCodes.Status404NotFound =>
                    ApiResponse<object>.NotFound("The requested resource was not found."),
                StatusCodes.Status405MethodNotAllowed =>
                    ApiResponse<object>.Fail(
                        "The HTTP method is not allowed for this resource.",
                        statusCode: StatusCodes.Status405MethodNotAllowed),
                _ => null
            };

            if (body is null)
            {
                return;
            }

            await ApiResponseWriter.WriteAsync(
                statusCodeContext.HttpContext,
                response.StatusCode,
                body);
        });
}
