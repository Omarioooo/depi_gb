using FluentValidation;
using KeycloakAuthService.Application.DTOs;

namespace KeycloakAuthService.Application.Validators;

public class LogoutRequestValidator : AbstractValidator<LogoutRequest>
{
    public LogoutRequestValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty().WithMessage("Refresh token is required.");
    }
}
