namespace HireMe.Contracts.Feedback.Responses
{
    public record FeedbackResponse(
        int Id,
        int JobConnectionId,
        string ToUserId,
        int Rating,
        string? Message,
        DateTime CreatedAt
    );
}
