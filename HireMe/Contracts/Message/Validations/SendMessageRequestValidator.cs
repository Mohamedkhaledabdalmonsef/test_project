using FluentValidation;
using HireMe.Contracts.Message.Requests;

namespace HireMe.Contracts.Message.Validations
{
    public class SendMessageRequestValidator : AbstractValidator<SendMessageRequest>
    {
        public SendMessageRequestValidator()
        {
            RuleFor(x => x.JobConnectionId)
                .GreaterThan(0)
                .WithMessage("Job connection ID must be greater than 0.");

            RuleFor(x => x.Content)
                .NotEmpty()
                .WithMessage("Message content cannot be empty.")
                .MaximumLength(2000)
                .WithMessage("Message content cannot exceed 2000 characters.");
        }
    }
}
