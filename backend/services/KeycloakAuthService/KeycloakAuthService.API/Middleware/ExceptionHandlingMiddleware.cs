using KeycloakAuthService.Application.Common;
using KeycloakAuthService.Application.Results;

namespace KeycloakAuthService.API.Middleware;

/// <summary>
/// Converts every unhandled exception into the shared API response envelope.
/// Internal details are logged, never returned to the client.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppException exception)
        {
            _logger.LogWarning(
                exception,
                "Request {Method} {Path} failed with a handled error: {Message}",
                context.Request.Method,
                context.Request.Path,
                exception.Message);

            await ApiResponseWriter.WriteAsync(
                context,
                exception.StatusCode,
                ApiResponse<object>.Fail(exception.Message, statusCode: exception.StatusCode),
                context.RequestAborted);
        }
        catch (Exception exception)
            when (!context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogError(
                exception,
                "Unhandled exception while processing {Method} {Path}.",
                context.Request.Method,
                context.Request.Path);

            await ApiResponseWriter.WriteAsync(
                context,
                StatusCodes.Status500InternalServerError,
                ApiResponse<object>.InternalServerError(),
                context.RequestAborted);
        }
    }
}
