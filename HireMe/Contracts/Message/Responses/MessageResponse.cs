namespace HireMe.Contracts.Message.Responses
{
    public record MessageResponse(
        int Id,
        int JobConnectionId,
        string SenderId,
        string SenderName,
        string Content,
        DateTime SentAt,
        bool IsRead,
        DateTime? ReadAt
    );
}
