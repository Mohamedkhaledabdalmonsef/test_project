using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HireMe.Contracts.Message.Responses;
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
        public ChatHub(ILogger<ChatHub> logger)
        {
            _logger = logger;
        }
        // Client calls this when opening a specific chat
        public async Task JoinChat(int jobConnectionId)
        {
            string groupName = $"Chat_{jobConnectionId}";
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        }

        // Client calls this when leaving/closing a specific chat
        public async Task LeaveChat(int jobConnectionId)
        {
            string groupName = $"Chat_{jobConnectionId}";
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        }
    }
}
