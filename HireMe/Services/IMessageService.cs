using HireMe.Consts;
using HireMe.Contracts.Message.Requests;
using HireMe.Contracts.Message.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Hubs;
using HireMe.Models;
using HireMe.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services
{
    public interface IMessageService
    {
        Task<Result<ChatMessageResponse>> SendMessageAsync(string senderId, SendMessageRequest request, CancellationToken cancellationToken = default);
        Task<Result<ChatResponse>> GetChatAsync(string userId, int jobConnectionId, CancellationToken cancellationToken = default);
        Task<Result> MarkMessagesAsReadAsync(string userId, MarkMessagesAsReadRequest request, CancellationToken cancellationToken = default);
    }

    public class MessageService : IMessageService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<MessageService> _logger;
        private readonly IHubContext<ChatHub, IChatClient> _chatHubContext;
        private readonly INotificationService _notificationService;
        private readonly IChatPresenceService _chatPresenceService;

        public MessageService(
            AppDbContext context, 
            ILogger<MessageService> logger, 
            IHubContext<ChatHub, IChatClient> chatHubContext,
            INotificationService notificationService,
            IChatPresenceService chatPresenceService)
        {
            _context = context;
            _logger = logger;
            _chatHubContext = chatHubContext;
            _notificationService = notificationService;
            _chatPresenceService = chatPresenceService;
        }

        // (Done) TODO : send message to connected users via SignalR or notification if not open chat
        // (Done) TODO : when a message is sent, check if the recipient is connected to the chat and if not send him a notification about the new message
        public async Task<Result<ChatMessageResponse>> SendMessageAsync(string senderId, SendMessageRequest request, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("User {UserId} attempting to send message to job connection {JobConnectionId}", senderId, request.JobConnectionId);


            // Retrieve the job connection with participants
            var jobConnection = await _context.JobConnections
                .Include(jc => jc.Worker)
                .Include(jc => jc.Employer)
                .FirstOrDefaultAsync(jc => jc.Id == request.JobConnectionId, cancellationToken);

            if (jobConnection is null)
            {
                _logger.LogWarning("Job connection {JobConnectionId} not found", request.JobConnectionId);
                return Result.Failure<ChatMessageResponse>(MessageErrors.JobConnectionNotFound);
            }

            // Check if user is part of this job connection
            if (jobConnection.WorkerId != senderId && jobConnection.EmployerId != senderId)
            {
                _logger.LogWarning("User {UserId} attempted to send message to unauthorized job connection {JobConnectionId}", senderId, request.JobConnectionId);
                return Result.Failure<ChatMessageResponse>(MessageErrors.UnauthorizedMessage);
            }

            // Check if job connection is active
            if (jobConnection.Status != JobConnectionStatus.Active)
            {
                _logger.LogWarning("User {UserId} attempted to send message to inactive job connection {JobConnectionId} with status {Status}", 
                    senderId, request.JobConnectionId, jobConnection.Status);
                return Result.Failure<ChatMessageResponse>(MessageErrors.JobConnectionNotActive);
            }

            // Check if interaction period has ended
            if (DateTime.UtcNow > jobConnection.InteractionEndDate)
            {
                _logger.LogWarning("User {UserId} attempted to send message after interaction period ended for job connection {JobConnectionId}", 
                    senderId, request.JobConnectionId);
                return Result.Failure<ChatMessageResponse>(MessageErrors.InteractionPeriodEnded);
            }

            // Create the message
            var message = new Message
            {
                JobConnectionId = request.JobConnectionId,
                SenderId = senderId,
                Content = request.Content.Trim(),
                SentAt = DateTime.UtcNow,
                IsRead = false
            };

            await _context.Messages.AddAsync(message, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("User {UserId} successfully sent message", senderId);



            // Notify connected receiver via SignalR (IsMine = false for receiver)
            var receiverMessageResponse = GenerateChatMessageResponse(message, false);

            string groupName = $"Chat_{request.JobConnectionId}";
            // broadcast message to all connections in this chat except the sender

            await _chatHubContext.Clients.Group(groupName)
                .ReceiveChatMessage(receiverMessageResponse);

            // Send notification to recipient if they are not actively viewing this chat
            var recipientId = senderId == jobConnection.WorkerId ? jobConnection.EmployerId : jobConnection.WorkerId;
            
            // Check if recipient is currently in this chat room
            var isRecipientInChat = _chatPresenceService.IsUserInChatRoom(recipientId, request.JobConnectionId);
            
            if (!isRecipientInChat)
            {
                // Recipient is not viewing this chat, send FCM notification
                var senderName = senderId == jobConnection.WorkerId 
                    ? $"{jobConnection.Worker?.FirstName} {jobConnection.Worker?.LastName}"
                    : $"{jobConnection.Employer?.FirstName} {jobConnection.Employer?.LastName}";
                
                _logger.LogInformation("Recipient {RecipientId} is not in chat room {JobConnectionId}, sending FCM notification", 
                    recipientId, request.JobConnectionId);
                
                await _notificationService.SendNotificationAsync(
                    recipientId,
                    Enums.NotificationType.NewMessage,
                    "رسالة جديدة",
                    $"{senderName}: {(message.Content.Length > 50 ? message.Content.Substring(0, 50) + "..." : message.Content)}",
                    message.Id,
                    new Dictionary<string, string> 
                    { 
                        { "jobConnectionId", request.JobConnectionId.ToString() },
                        { "messageId", message.Id.ToString() }
                    });
            }
            else
            {
                _logger.LogInformation("Recipient {RecipientId} is actively viewing chat room {JobConnectionId}, skipping notification", 
                    recipientId, request.JobConnectionId);
            }

            var senderMessageResponse = GenerateChatMessageResponse(message, true);

            return Result.Success(senderMessageResponse);
        }

        private ChatMessageResponse  GenerateChatMessageResponse (Message message, bool isMine)
        {
            return new ChatMessageResponse(
                message.Id,
                message.Content,
                message.SentAt,
                message.IsRead,
                message.ReadAt,
                isMine,
                message.SenderId
            );
        }

        public async Task<Result<ChatResponse>> GetChatAsync(string userId, int jobConnectionId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("User {UserId} attempting to load chat for job connection {JobConnectionId}", userId, jobConnectionId);

            // Retrieve the job connection with participants and messages
            var jobConnection = await _context.JobConnections
                .Where(jc => jc.Id == jobConnectionId)
                .Select(jc => new {
                    jc.Id,
                    jc.WorkerId,
                    jc.EmployerId,
                    jc.Status,
                    jc.InteractionEndDate,
                    Worker = new {  jc.Worker!.FirstName, jc.Worker.LastName, jc.Worker.ImageProfile },
                    Employer = new { jc.Employer!.FirstName, jc.Employer.LastName, jc.Employer.ImageProfile } 
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (jobConnection is null)
            {
                _logger.LogWarning("Job connection {JobConnectionId} not found", jobConnectionId);
                return Result.Failure<ChatResponse>(MessageErrors.JobConnectionNotFound);
            }

            // Check if user is part of this job connection
            if (jobConnection.WorkerId != userId && jobConnection.EmployerId != userId)
            {
                _logger.LogWarning("User {UserId} attempted to access unauthorized job connection {JobConnectionId}", userId, jobConnectionId);
                return Result.Failure<ChatResponse>(MessageErrors.UnauthorizedMessage);
            }

            // Determine the other participant
            var otherParticipant = jobConnection.WorkerId == userId
                ? new OtherParticipantResponse(
                    jobConnection.EmployerId,
                    $"{jobConnection.Employer.FirstName} {jobConnection.Employer.LastName}",
                    string.IsNullOrEmpty(jobConnection.Employer.ImageProfile) ? null : ImageProfileSettings.GetImageProfileUrl(jobConnection.Employer.ImageProfile))
                : new OtherParticipantResponse(
                    jobConnection.WorkerId,
                    $"{jobConnection.Worker.FirstName} {jobConnection.Worker.LastName}",
                    string.IsNullOrEmpty(jobConnection.Worker.ImageProfile) ? null : ImageProfileSettings.GetImageProfileUrl(jobConnection.Worker.ImageProfile));


            // Retrieve last 20 messages for this job connection
            var messages = await _context.Messages
                .Where(m => m.JobConnectionId == jobConnectionId)
                .OrderByDescending(m => m.SentAt)
                .Take(20)
                .Select(m => new ChatMessageResponse(
                    m.Id,
                    m.Content,
                    m.SentAt,
                    m.IsRead,
                    m.ReadAt,
                    m.SenderId == userId,
                    m.SenderId
                ))
                .ToListAsync(cancellationToken);

            // Reverse to get chronological order (oldest to newest)
            messages.Reverse();



            // Check if user can chat: connection is active and within interaction period
            var canChat = jobConnection.Status == JobConnectionStatus.Active && 
                          DateTime.UtcNow < jobConnection.InteractionEndDate;

            var response = new ChatResponse(
                jobConnectionId,
                otherParticipant,
                messages,
                canChat
            );

            _logger.LogInformation("User {UserId} successfully loaded chat for job connection {JobConnectionId} with {MessageCount} messages", 
                userId, jobConnectionId, messages.Count);

            return Result.Success(response);
        }

        public async Task<Result> MarkMessagesAsReadAsync(string userId, MarkMessagesAsReadRequest request, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("User {UserId} attempting to mark {MessageCount} messages as read for job connection {JobConnectionId}", 
                userId, request.MessageIds.Length, request.JobConnectionId);

            // Retrieve the job connection
            var jobConnection = await _context.JobConnections
                .AsNoTracking()
                .FirstOrDefaultAsync(jc => jc.Id == request.JobConnectionId, cancellationToken);

            if (jobConnection is null)
            {
                _logger.LogWarning("Job connection {JobConnectionId} not found", request.JobConnectionId);
                return Result.Failure(MessageErrors.JobConnectionNotFound);
            }

            // Check if user is part of this job connection
            if (jobConnection.WorkerId != userId && jobConnection.EmployerId != userId)
            {
                _logger.LogWarning("User {UserId} attempted to mark messages as read for unauthorized job connection {JobConnectionId}", 
                    userId, request.JobConnectionId);
                return Result.Failure(MessageErrors.UnauthorizedMessage);
            }

            // Mark messages as read using ExecuteUpdate for better performance
            var readAt = DateTime.UtcNow;
            var affectedRows = await _context.Messages
                .Where(m => request.MessageIds.Contains(m.Id) 
                    && m.JobConnectionId == request.JobConnectionId
                    && m.SenderId != userId  // Only mark messages received by this user
                    && !m.IsRead)  // Only mark unread messages
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(m => m.IsRead, true)
                    .SetProperty(m => m.ReadAt, readAt)
                    .SetProperty(m => m.UpdatedAt, readAt),
                    cancellationToken);

            if (affectedRows == 0)
            {
                _logger.LogInformation("No unread messages found to mark as read for user {UserId}", userId);
                return Result.Success();
            }

            _logger.LogInformation("User {UserId} marked {MessageCount} messages as read in job connection {JobConnectionId}", 
                userId, affectedRows, request.JobConnectionId);

            // Notify connected clients via SignalR to update read status in real-time
            string groupName = $"Chat_{request.JobConnectionId}";
            await _chatHubContext.Clients.Group(groupName)
                .MarkChatMessagesAsRead(request.MessageIds);

            return Result.Success();
        }
    }

}
