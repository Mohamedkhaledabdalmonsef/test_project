namespace HireMe.Contracts.Message.Requests
{
    public record MarkMessagesAsReadRequest(
        int JobConnectionId,
        int[] MessageIds
    );
}
