using FluentValidation;
using KeycloakAuthService.Application.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace KeycloakAuthService.API.Validation;

/// <summary>
/// Runs the FluentValidation validator registered for each action argument and
/// returns the shared 422 envelope when validation fails.
/// </summary>
public sealed class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());

            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var validationContext = new ValidationContext<object>(argument);
            var result = await validator.ValidateAsync(
                validationContext,
                context.HttpContext.RequestAborted);

            if (result.IsValid)
            {
                continue;
            }

            var errors = result.Errors
                .Select(failure => failure.ErrorMessage)
                .Distinct()
                .ToList();

            context.Result = new ObjectResult(ApiResponse<object>.ValidationError(errors))
            {
                StatusCode = StatusCodes.Status422UnprocessableEntity
            };

            return;
        }

        await next();
    }
}
