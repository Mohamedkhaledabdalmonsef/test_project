namespace HireMe.Contracts.Feedback.Requests
{
    public record UpdateFeedbackRequest(
        int JobConnectionId,
        int Rating,
        string? Message
    );
}
