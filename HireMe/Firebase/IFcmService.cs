namespace HireMe.Firebase;

public interface IFcmService
{
    Task<bool> SendPushNotificationAsync(string fcmToken, string title, string body, Dictionary<string, string>? data = null);
}
