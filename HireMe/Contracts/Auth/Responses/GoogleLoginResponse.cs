namespace HireMe.Contracts.Auth.Responses
{
    public class GoogleLoginResponse
    {
        public AuthResponse? Auth { get; set; }
        public UserTypeSelectionRequiredResponse? UserTypeSelection { get; set; }
    }
}
