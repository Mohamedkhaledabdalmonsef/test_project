using FluentValidation;
using HireMe.Contracts.Auth.Requests;

namespace HireMe.Contracts.Auth.Validations
{
    public class GoogleMobileLoginRequestValidator : AbstractValidator<GoogleMobileLoginRequest>
    {
        public GoogleMobileLoginRequestValidator()
        {
            RuleFor(x => x.IdToken)
                .NotEmpty()
                .WithMessage("Google ID token is required.");
        }
    }
}
