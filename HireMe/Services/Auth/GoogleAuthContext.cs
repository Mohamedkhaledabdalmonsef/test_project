using HireMe.Cache;

namespace HireMe.Services
{
    public interface IGoogleAuthContext
    {
        string? SessionId { get; set; }
        GoogleLoginData? UserData { get; set; }
    }

    public class GoogleAuthContext : IGoogleAuthContext
    {
        public string? SessionId { get; set; }
        public GoogleLoginData? UserData { get; set; }
    }
}
