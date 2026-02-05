namespace HireMe.Contracts.Feedback.Requests
{
    public record UpdateFeedbackRequest(
        int Rating,
        string? Message
    );
}
