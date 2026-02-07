namespace HireMe.Contracts.Notification.Requests;

public record RegisterDeviceTokenRequest(
    string FcmToken
);
