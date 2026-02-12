namespace HireMe.Contracts.Auth.Responses
{
    public class UserTypeSelectionRequiredResponse
    {
        public string SessionId { get; set; }
        public string Email { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Message { get; set; }
    }
}
