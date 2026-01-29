namespace HireMe.Contracts.JobConnection.Responses
{
    public class PersonInfoResponse
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
    }

    public class StillWorkingConnectionResponse
    {
        // Connection info
        public int Id { get; set; }
        public string JobTitle { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime InteractionEndDate { get; set; }
        public string Status { get; set; } = string.Empty;

        // Person info (the other party)
        public PersonInfoResponse Person { get; set; } = new PersonInfoResponse();

        // Action flags
        public bool CanChat { get; set; }
        public bool CanFeedback { get; set; }
        public bool CanReport { get; set; }
    }
}
