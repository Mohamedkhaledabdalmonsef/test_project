namespace HireMe.Contracts.Notification.Requests;

public record NotificationListRequest(
    int PageNumber = 1,
    int PageSize = 20
);
