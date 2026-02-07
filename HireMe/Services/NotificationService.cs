using System.Text.Json;
using HireMe.Contracts.Notification.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Hubs;
using HireMe.Models;
using HireMe.Persistence;
using Mapster;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services;

public interface INotificationService
{
    Task<Result> SendNotificationAsync(
        string userId, 
        NotificationType type, 
        string title, 
        string body, 
        int? relatedEntityId = null, 
        Dictionary<string, string>? data = null);
    
    Task<Result<IEnumerable<NotificationResponse>>> GetUserNotificationsAsync(
        string userId, 
        int pageNumber = 1, 
        int pageSize = 20);
    
    Task<Result> MarkAsReadAsync(int notificationId, string userId);
    
    Task<Result> MarkAllAsReadAsync(string userId);
    
    Task<Result<int>> GetUnreadCountAsync(string userId);
    
    Task<Result> RegisterDeviceTokenAsync(string userId, string fcmToken);
}

public class NotificationService : INotificationService
{
    private readonly AppDbContext _context;
    private readonly IHubContext<RealtimeHub, IRealtimeClient> _realtimeHubContext;
    private readonly IPresenceService _presenceService;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        AppDbContext context,
        IHubContext<RealtimeHub, IRealtimeClient> realtimeHubContext,
        IPresenceService presenceService,
        ILogger<NotificationService> logger)
    {
        _context = context;
        _realtimeHubContext = realtimeHubContext;
        _presenceService = presenceService;
        _logger = logger;
    }

    public async Task<Result> SendNotificationAsync(
        string userId,
        NotificationType type,
        string title,
        string body,
        int? relatedEntityId = null,
        Dictionary<string, string>? data = null)
    {
        try
        {
            _logger.LogInformation("Sending notification of type {Type} to user {UserId}", type, userId);

            // Create notification entity
            var notification = new Notification
            {
                UserId = userId,
                Type = type,
                Title = title,
                Body = body,
                Data = data != null ? JsonSerializer.Serialize(data) : null,
                RelatedEntityId = relatedEntityId,
                IsRead = false
            };

            // Save to database
            await _context.Notifications.AddAsync(notification);
            await _context.SaveChangesAsync();

            // Map to response
            var notificationResponse = notification.Adapt<NotificationResponse>();

            // Check if user is online
            var isOnline = _presenceService.IsUserOnline(userId);

            if (isOnline)
            {
                // Send via SignalR to online user
                _logger.LogInformation("User {UserId} is online, sending notification via SignalR", userId);
                await _realtimeHubContext.Clients.User(userId).ReceiveNotification(notificationResponse);
            }
            else
            {
                // User is offline, send via FCM (to be implemented)
                _logger.LogInformation("User {UserId} is offline, attempting to send push notification", userId);
                // await SendPushNotificationAsync(userId, title, body, data);
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending notification to user {UserId}", userId);
            return Result.Failure(NotificationErrors.SendFailed);
        }
    }


    public async Task<Result<IEnumerable<NotificationResponse>>> GetUserNotificationsAsync(string userId,int pageNumber = 1,int pageSize = 20)
    {
        try
        {
            _logger.LogInformation("Getting notifications for user {UserId}, page {PageNumber}", userId, pageNumber);

            var notifications = await _context.Notifications
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ProjectToType<NotificationResponse>()
                .ToListAsync();

            return Result.Success<IEnumerable<NotificationResponse>>(notifications);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting notifications for user {UserId}", userId);
            return Result.Failure<IEnumerable<NotificationResponse>>(NotificationErrors.RetrievalFailed);
        }
    }


    public async Task<Result> MarkAsReadAsync(int notificationId, string userId)
    {
        try
        {
            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == notificationId);

            if (notification is null)
            {
                _logger.LogWarning("Notification {NotificationId} not found", notificationId);
                return Result.Failure(NotificationErrors.NotificationNotFound);
            }

            if (notification.UserId != userId)
            {
                _logger.LogWarning("User {UserId} attempted to mark notification {NotificationId} as read, but it belongs to another user",
                    userId, notificationId);
                return Result.Failure(NotificationErrors.UnauthorizedAccess);
            }

            notification.IsRead = true;
            notification.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Notification {NotificationId} marked as read by user {UserId}", notificationId, userId);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking notification {NotificationId} as read", notificationId);
            return Result.Failure(NotificationErrors.UpdateFailed);
        }
    }


    public async Task<Result> MarkAllAsReadAsync(string userId)
    {
        try
        {
            var unreadNotifications = await _context.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ToListAsync();

            if (unreadNotifications.Count == 0)
            {
                return Result.Success();
            }

            foreach (var notification in unreadNotifications)
            {
                notification.IsRead = true;
                notification.UpdatedAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Marked {Count} notifications as read for user {UserId}", unreadNotifications.Count, userId);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking all notifications as read for user {UserId}", userId);
            return Result.Failure(NotificationErrors.UpdateFailed);
        }
    }


    public async Task<Result<int>> GetUnreadCountAsync(string userId)
    {
        try
        {
            var count = await _context.Notifications
                .CountAsync(n => n.UserId == userId && !n.IsRead);

            return Result.Success(count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting unread count for user {UserId}", userId);
            return Result.Failure<int>(NotificationErrors.RetrievalFailed);
        }
    }


    public async Task<Result> RegisterDeviceTokenAsync(string userId, string fcmToken)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);

            if (user is null)
            {
                _logger.LogWarning("User {UserId} not found when registering device token", userId);
                return Result.Failure(UserError.UserNotFound);
            }

            user.FcmToken = fcmToken;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Device token registered for user {UserId}", userId);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error registering device token for user {UserId}", userId);
            return Result.Failure(NotificationErrors.TokenRegistrationFailed);
        }
    }


    // STUB: FCM Push Notification - To be implemented later
    private async Task SendPushNotificationAsync(string userId, string title, string body, Dictionary<string, string>? data)
    {
        try
        {
            // Retrieve user's FCM token
            var user = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => new { u.FcmToken })
                .FirstOrDefaultAsync();

            if (user?.FcmToken == null)
            {
                _logger.LogWarning("No FCM token found for user {UserId}, cannot send push notification", userId);
                return;
            }

            // TODO: Implement FCM push notification
            // Example implementation pattern:
            // 1. Initialize FirebaseApp with credentials
            // 2. Create FCM message with token, title, body, data
            // 3. Send via FirebaseMessaging.DefaultInstance.SendAsync()
            // 4. Handle invalid token errors (remove token if expired)

            _logger.LogInformation("FCM push notification stub called for user {UserId} (not yet implemented)", userId);

            // When implementing FCM, use this pattern:
            // var message = new Message
            // {
            //     Token = user.FcmToken,
            //     Notification = new FirebaseAdmin.Messaging.Notification
            //     {
            //         Title = title,
            //         Body = body
            //     },
            //     Data = data
            // };
            // await FirebaseMessaging.DefaultInstance.SendAsync(message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in push notification stub for user {UserId}", userId);
            // Don't throw - notification was saved to DB, push is just a bonus delivery method
        }
    }
}
