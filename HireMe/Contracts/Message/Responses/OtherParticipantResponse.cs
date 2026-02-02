namespace HireMe.Contracts.Message.Responses
{
    public record OtherParticipantResponse(
        string Id,
        string Name,
        string? ImageUrl
    );
}
