using HireMe.Enums;

namespace HireMe.Contracts.Auth.Requests
{
    public class CompleteGoogleRegistrationRequest
    {
        public string SessionId { get; set; }
        public UserType UserType { get; set; }
    }
}
