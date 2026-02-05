namespace HireMe.Contracts.Message.Responses
{
    public record ChatMessageResponse(
        int Id,
        string Content,
        DateTime SentAt,
        bool IsRead,
        DateTime? ReadAt,
        bool IsMine,
        string SenderId
    );
}
