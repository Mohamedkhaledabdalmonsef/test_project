using FluentValidation;

namespace HireMe.Contracts.Message.Validations
{
    public class MarkMessagesAsReadRequestValidator : AbstractValidator<Requests.MarkMessagesAsReadRequest>
    {
        public MarkMessagesAsReadRequestValidator()
        {
            RuleFor(x => x.JobConnectionId)
                .GreaterThan(0)
                .WithMessage("JobConnectionId must be greater than 0.");

            RuleFor(x => x.MessageIds)
                .NotNull()
                .WithMessage("MessageIds cannot be null.")
                .NotEmpty()
                .WithMessage("MessageIds cannot be empty.")
                .Must(ids => ids.All(id => id > 0))
                .WithMessage("All message IDs must be greater than 0.");
        }
    }
}
