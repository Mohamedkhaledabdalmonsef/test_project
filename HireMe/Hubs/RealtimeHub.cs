using HireMe.Contracts.Notification.Responses;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace HireMe.Hubs;

public interface IRealtimeClient
{
    Task ReceiveNotification(NotificationResponse notification);
}

[Authorize]
public class RealtimeHub : Hub<IRealtimeClient>
{
    private readonly IPresenceService _presenceService;
    private readonly ILogger<RealtimeHub> _logger;

    public RealtimeHub(IPresenceService presenceService, ILogger<RealtimeHub> logger)
    {
        _presenceService = presenceService;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        
        if (!string.IsNullOrEmpty(userId))
        {
            _presenceService.MarkUserOnline(userId);
            _logger.LogInformation("User {UserId} connected to RealtimeHub. ConnectionId: {ConnectionId}", 
                userId, Context.ConnectionId);
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier;
        
        if (!string.IsNullOrEmpty(userId))
        {
            _presenceService.MarkUserOffline(userId);
            _logger.LogInformation("User {UserId} disconnected from RealtimeHub. ConnectionId: {ConnectionId}", 
                userId, Context.ConnectionId);
        }

        await base.OnDisconnectedAsync(exception);
    }
}
