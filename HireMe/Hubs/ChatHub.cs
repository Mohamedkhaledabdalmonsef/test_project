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
        
    }
}