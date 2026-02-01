namespace HireMe.Contracts.Message.Requests
{
    public record SendMessageRequest(
        int JobConnectionId,
        string Content
    );
}
