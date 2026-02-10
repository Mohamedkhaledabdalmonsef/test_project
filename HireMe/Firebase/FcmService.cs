using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Options;

namespace HireMe.Firebase;

public class FcmService : IFcmService
{
    private readonly ILogger<FcmService> _logger;
    private readonly FirebaseApp _firebaseApp;

    public FcmService(IOptions<FcmSettings> fcmSettings, ILogger<FcmService> logger)
    {
        _logger = logger;

        try
        {
            // Check if Firebase app is already initialized
            if (FirebaseApp.DefaultInstance == null)
            {
                var credentialPath = fcmSettings.Value.ServiceAccountKeyPath;
                
                if (!File.Exists(credentialPath))
                {
                    _logger.LogError("Firebase service account key file not found at: {Path}", credentialPath);
                    throw new FileNotFoundException($"Firebase service account key file not found at: {credentialPath}");
                }

                _firebaseApp = FirebaseApp.Create(new AppOptions()
                {
                    Credential = GoogleCredential.FromFile(credentialPath)
                });

                _logger.LogInformation("Firebase app initialized successfully");
            }
            else
            {
                _firebaseApp = FirebaseApp.DefaultInstance;
                _logger.LogInformation("Using existing Firebase app instance");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize Firebase app");
            throw;
        }
    }

    public async Task<bool> SendPushNotificationAsync(
        string fcmToken, 
        string title, 
        string body, 
        Dictionary<string, string>? data = null)
    {
        try
        {
            var message = new Message
            {
                Token = fcmToken,
                Notification = new Notification
                {
                    Title = title,
                    Body = body
                },
                Data = data,
                Android = new AndroidConfig
                {
                    TimeToLive = TimeSpan.FromDays(1),
                    Priority = Priority.High,
                    Notification = new AndroidNotification
                    {
                        Sound = "default",
                        Color = "#FF0000"
                    },
                },
                // iOS specific options
                Apns = new ApnsConfig
                {
                    Aps = new Aps
                    {
                        Sound = "default",
                        Badge = 1
                    }
                }
            };

            var response = await FirebaseMessaging.DefaultInstance.SendAsync(message);
            
            _logger.LogInformation("Successfully sent FCM notification to token {Token}. Response: {Response}", 
                MaskToken(fcmToken), response);
            
            return true;
        }
        catch (FirebaseMessagingException ex) when (ex.MessagingErrorCode == MessagingErrorCode.Unregistered)
        {
            _logger.LogWarning("FCM token is invalid or unregistered: {Token}. Token should be removed from database.", 
                MaskToken(fcmToken));
            return false;
        }
        catch (FirebaseMessagingException ex)
        {
            _logger.LogError(ex, "Firebase messaging error while sending notification. Error code: {ErrorCode}", 
                ex.MessagingErrorCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while sending FCM notification");
            return false;
        }
    }

    private string MaskToken(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length < 20)
            return "***";
        
        return $"{token.Substring(0, 10)}...{token.Substring(token.Length - 10)}";
    }
}
