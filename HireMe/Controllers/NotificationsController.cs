using HireMe.Contracts.Notification.Requests;
using HireMe.Contracts.Notification.Responses;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HireMe.Controllers;

[Route("[controller]")]
[ApiController]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    /// <summary>
    /// Get paginated list of notifications for the authenticated user
    /// </summary>
    /// <param name="pageNumber">Page number (default: 1)</param>
    /// <param name="pageSize">Page size (default: 20)</param>
    /// <returns>List of notifications ordered by newest first</returns>
    /// <remarks>
    /// Returns notifications with details including type, title, body, read status, and creation date.
    /// </remarks>
    /// <response code="200">Returns the list of notifications</response>
    /// <response code="400">Failed to retrieve notifications</response>
    /// <response code="401">User is not authenticated</response>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<NotificationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var result = await _notificationService.GetUserNotificationsAsync(userId, pageNumber, pageSize);

        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    /// <summary>
    /// Mark a specific notification as read
    /// </summary>
    /// <param name="id">Notification ID</param>
    /// <returns>Success or error result</returns>
    /// <remarks>
    /// **Possible Errors:**
    /// - **Notification.NotFound**: Notification not found.
    /// - **Notification.UnauthorizedAccess**: You are not authorized to access this notification.
    /// </remarks>
    /// <response code="200">Notification marked as read successfully</response>
    /// <response code="400">Invalid request or business rule violation</response>
    /// <response code="401">User is not authenticated</response>
    [HttpPost("{id}/read")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAsRead(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var result = await _notificationService.MarkAsReadAsync(id, userId);

        return result.IsSuccess ? Ok() : BadRequest(result.Error);
    }

    /// <summary>
    /// Mark all notifications as read for the authenticated user
    /// </summary>
    /// <returns>Success or error result</returns>
    /// <response code="200">All notifications marked as read successfully</response>
    /// <response code="400">Failed to mark notifications as read</response>
    /// <response code="401">User is not authenticated</response>
    [HttpPost("read-all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var result = await _notificationService.MarkAllAsReadAsync(userId);

        return result.IsSuccess ? Ok() : BadRequest(result.Error);
    }

    /// <summary>
    /// Get the count of unread notifications for the authenticated user
    /// </summary>
    /// <returns>Count of unread notifications</returns>
    /// <response code="200">Returns the unread count</response>
    /// <response code="400">Failed to retrieve unread count</response>
    /// <response code="401">User is not authenticated</response>
    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetUnreadCount()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var result = await _notificationService.GetUnreadCountAsync(userId);

        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    /// <summary>
    /// Register or update the FCM device token for push notifications
    /// </summary>
    /// <param name="request">FCM device token</param>
    /// <returns>Success or error result</returns>
    /// <remarks>
    /// Register your device token to receive push notifications when offline.
    /// If a token was previously registered, it will be replaced with the new one.
    /// </remarks>
    /// <response code="200">Device token registered successfully</response>
    /// <response code="400">Failed to register device token</response>
    /// <response code="401">User is not authenticated</response>
    [HttpPost("register-device")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RegisterDeviceToken([FromBody] RegisterDeviceTokenRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var result = await _notificationService.RegisterDeviceTokenAsync(userId, request.FcmToken);

        return result.IsSuccess ? Ok() : BadRequest(result.Error);
    }
}
