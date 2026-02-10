using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HireMe.Contracts.Message.Responses;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace HireMe.Hubs
{
    public interface IChatClient
    {
        Task ReceiveChatMessage(ChatMessageResponse chatMessageResponse);

        Task MarkChatMessagesAsRead(int[] MessagesId);
    }

    [Authorize]
    public class ChatHub : Hub <IChatClient>
    {
        private readonly ILogger<ChatHub> _logger;
        private readonly IChatPresenceService _chatPresenceService;

        public ChatHub(ILogger<ChatHub> logger, IChatPresenceService chatPresenceService)
        {
            _logger = logger;
            _chatPresenceService = chatPresenceService;
        }

        // Client calls this when opening a specific chat
        public async Task JoinChat(int jobConnectionId)
        {
            var userId = Context.UserIdentifier;
            string groupName = $"Chat_{jobConnectionId}";
            
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
            
            if (!string.IsNullOrEmpty(userId))
            {
                _chatPresenceService.JoinChatRoom(userId, jobConnectionId);
                _logger.LogInformation("User {UserId} joined chat room {JobConnectionId}", userId, jobConnectionId);
            }
        }

        // Client calls this when leaving/closing a specific chat
        public async Task LeaveChat(int jobConnectionId)
        {
            var userId = Context.UserIdentifier;
            string groupName = $"Chat_{jobConnectionId}";
            
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
            
            if (!string.IsNullOrEmpty(userId))
            {
                _chatPresenceService.LeaveChatRoom(userId, jobConnectionId);
                _logger.LogInformation("User {UserId} left chat room {JobConnectionId}", userId, jobConnectionId);
            }
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = Context.UserIdentifier;
            
            if (!string.IsNullOrEmpty(userId))
            {
                _chatPresenceService.RemoveUserFromAllChats(userId);
                _logger.LogInformation("User {UserId} disconnected from ChatHub. Removed from all chat rooms.", userId);
            }

            await base.OnDisconnectedAsync(exception);
        }
    }
}
