using FluentValidation;
using HireMe.Contracts.Notification.Requests;

namespace HireMe.Contracts.Notification.Validators;

public class RegisterDeviceTokenRequestValidator : AbstractValidator<RegisterDeviceTokenRequest>
{
    public RegisterDeviceTokenRequestValidator()
    {
        RuleFor(x => x.FcmToken)
            .NotEmpty().WithMessage("FCM token is required")
            .MinimumLength(100).WithMessage("Invalid FCM token format")
            .MaximumLength(500).WithMessage("Invalid FCM token format");
    }
}
