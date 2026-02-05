namespace HireMe.Contracts.Feedback.Responses
{
    public record ReceivedFeedbackResponse(
        int Id,
        int JobConnectionId,
        int Rating,
        string? Message,
        DateTime CreatedAt,
        FromUserInfo FromUser
    );

    public record FromUserInfo(
        string Id,
        string Name,
        string? ImageUrl
    );
}
