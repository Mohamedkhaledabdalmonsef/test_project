using HireMe.Enums;

namespace HireMe.Contracts.Notification.Responses;

public record NotificationResponse(
    int Id,
    NotificationType Type,
    string Title,
    string Body,
    string? Data,
    int? RelatedEntityId,
    bool IsRead,
    DateTime CreatedAt
);
