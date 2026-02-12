using HireMe.CustomResult;

namespace HireMe.CustomErrors
{
    public static class ExternalAuthError
    {
        public static Error AuthenticationFailed = new Error(
            "ExternalAuth.AuthenticationFailed",
            "External authentication failed. Please try again."
        );

        public static Error UserEmailNotFound = new Error(
            "ExternalAuth.UserEmailNotFound",
            "User email not found in external provider claims."
            );

        public static Error UserEmailNotVerified = new Error(
            "ExternalAuth.UserEmailNotVerified",
            "Your Google account email is not verified. Please verify your email in Google account settings before logging in."
            );

        public static Error InvalidGoogleToken = new Error(
            "ExternalAuth.InvalidGoogleToken",
            "Invalid Google ID token. Please try again."
            );

        public static Error InvalidOrExpiredSession = new Error(
            "ExternalAuth.InvalidOrExpiredSession",
            "Your session has expired. Please login again."
            );

        public static Error UserTypeSelectionRequired = new Error(
            "ExternalAuth.UserTypeSelectionRequired",
            "Please select your user type to complete registration."
            );
    }
}
