namespace HireMe.Contracts.Message.Responses
{
    public record ChatResponse(
        int JobConnectionId,
        OtherParticipantResponse OtherParticipant,
        List<ChatMessageResponse> Messages,
        bool CanChat
    );
}
