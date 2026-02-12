using System.Text.Json;
using HireMe.Contracts.Notification.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Firebase;
using HireMe.Models;
using HireMe.Persistence;
using Mapster;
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
    private readonly IFcmService _fcmService;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        AppDbContext context,
        IFcmService fcmService,
        ILogger<NotificationService> logger)
    {
        _context = context;
        _fcmService = fcmService;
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

            // Send via FCM push notification
            _logger.LogInformation("Sending notification to user {UserId} via FCM", userId);
            await SendPushNotificationAsync(userId, title, body,((int)type), data);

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


    private async Task SendPushNotificationAsync(string userId, string title, string body,int type, Dictionary<string, string>? data)
    {
        try
        {
            // Retrieve user's FCM token
            var user = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => new { u.Id, u.FcmToken })
                .FirstOrDefaultAsync();

            if (user?.FcmToken == null)
            {
                _logger.LogWarning("No FCM token found for user {UserId}, cannot send push notification", userId);
                return;
            }

            _logger.LogInformation("Sending FCM push notification to user {UserId}", userId);
            
            // Add title, body, and type to data dictionary
            var notificationData = data ?? new Dictionary<string, string>();
            notificationData["title"] = title;
            notificationData["body"] = body;
            notificationData["type"] = type.ToString();
            
            // Send push notification via FCM
            var success = await _fcmService.SendPushNotificationAsync(
                user.FcmToken, 
                title, 
                body, 
                notificationData);

            // If token is invalid/unregistered, remove it from database
            if (!success)
            {
                _logger.LogWarning("FCM token is invalid for user {UserId}, removing from database", userId);
                var userEntity = await _context.Users.FirstOrDefaultAsync(u => u.Id == user.Id);
                if (userEntity != null)
                {
                    userEntity.FcmToken = null;
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Removed invalid FCM token for user {UserId}", userId);
                }
            }
            else
            {
                _logger.LogInformation("FCM push notification sent successfully to user {UserId}", userId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending FCM push notification to user {UserId}", userId);
            // Don't throw - notification was saved to DB, push is just a bonus delivery method
        }
    }
}
