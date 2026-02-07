using HireMe.CustomResult;

namespace HireMe.CustomErrors;

public static class NotificationErrors
{
    public static readonly Error NotificationNotFound =
        new("Notification.NotFound", "Notification not found.");

    public static readonly Error UnauthorizedAccess =
        new("Notification.UnauthorizedAccess", "You are not authorized to access this notification.");

    public static readonly Error SendFailed =
        new("Notification.SendFailed", "Failed to send notification.");

    public static readonly Error RetrievalFailed =
        new("Notification.RetrievalFailed", "Failed to retrieve notifications.");

    public static readonly Error UpdateFailed =
        new("Notification.UpdateFailed", "Failed to update notification.");

    public static readonly Error TokenRegistrationFailed =
        new("Notification.TokenRegistrationFailed", "Failed to register device token.");

    public static readonly Error FcmTokenInvalid =
        new("Notification.FcmTokenInvalid", "The provided FCM token is invalid or expired.");
}
