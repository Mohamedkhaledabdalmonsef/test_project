using FluentValidation;

namespace HireMe.Contracts.Report.Validations;

public class CreateReportRequestValidator : AbstractValidator<CreateReportRequest>
{
    public CreateReportRequestValidator()
    {
        RuleFor(x => x.TargetType)
            .IsInEnum()
            .WithMessage("Target type must be a valid value (Job=0, ChatMessage=1, Question=2, Feedback=3, Answer=4, Application=5).");

        RuleFor(x => x.TargetId)
            .GreaterThan(0)
            .WithMessage("Target ID must be greater than 0.");
    }
}
