using FluentValidation;
using HireMe.Contracts.Auth.Requests;
using HireMe.Enums;

namespace HireMe.Contracts.Auth.Validations
{
    public class CompleteGoogleRegistrationRequestValidator : AbstractValidator<CompleteGoogleRegistrationRequest>
    {
        public CompleteGoogleRegistrationRequestValidator()
        {
            RuleFor(x => x.SessionId)
                .NotEmpty()
                .WithMessage("Session ID is required.");

            RuleFor(x => x.UserType)
                .NotEqual(UserType.UnDefined)
                .WithMessage("User type is required.")
                .IsInEnum()
                .WithMessage("Invalid user type.");
        }
    }
}
