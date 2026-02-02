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
        Task<Result> SendMessageAsync(string senderId, SendMessageRequest request, CancellationToken cancellationToken = default);
        Task<Result<ChatResponse>> GetChatAsync(string userId, int jobConnectionId, CancellationToken cancellationToken = default);
    }

    public class MessageService : IMessageService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<MessageService> _logger;

        private readonly IHubContext<ChatHub, IChatClient> _chatHubContext;

        public MessageService(AppDbContext context, ILogger<MessageService> logger, IHubContext<ChatHub, IChatClient> chatHubContext)
        {
            _context = context;
            _logger = logger;
            _chatHubContext = chatHubContext;
        }

        // TODO : send message to connected users via SignalR or notification if not open chat
        public async Task<Result> SendMessageAsync(string senderId, SendMessageRequest request, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("User {UserId} attempting to send message to job connection {JobConnectionId}", senderId, request.JobConnectionId);


            // Retrieve the job connection with participants
            var jobConnection = await _context.JobConnections
                .FirstOrDefaultAsync(jc => jc.Id == request.JobConnectionId, cancellationToken);

            if (jobConnection is null)
            {
                _logger.LogWarning("Job connection {JobConnectionId} not found", request.JobConnectionId);
                return Result.Failure(MessageErrors.JobConnectionNotFound);
            }

            // Check if user is part of this job connection
            if (jobConnection.WorkerId != senderId && jobConnection.EmployerId != senderId)
            {
                _logger.LogWarning("User {UserId} attempted to send message to unauthorized job connection {JobConnectionId}", senderId, request.JobConnectionId);
                return Result.Failure(MessageErrors.UnauthorizedMessage);
            }

            // Check if job connection is active
            if (jobConnection.Status != JobConnectionStatus.Active)
            {
                _logger.LogWarning("User {UserId} attempted to send message to inactive job connection {JobConnectionId} with status {Status}", 
                    senderId, request.JobConnectionId, jobConnection.Status);
                return Result.Failure(MessageErrors.JobConnectionNotActive);
            }

            // Check if interaction period has ended
            if (DateTime.UtcNow > jobConnection.InteractionEndDate)
            {
                _logger.LogWarning("User {UserId} attempted to send message after interaction period ended for job connection {JobConnectionId}", 
                    senderId, request.JobConnectionId);
                return Result.Failure(MessageErrors.InteractionPeriodEnded);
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

            // Notify connected clients via SignalR
            var chatMessageResponse = new ChatMessageResponse(
                message.Id,
                message.Content,
                message.SentAt,
                message.IsRead,
                message.ReadAt,
                false // IsMine = false for the receiver
            );
            string receiverId = GetReceiverId(jobConnection, senderId);
            // broadcast message to receiver
            await _chatHubContext.Clients.User(receiverId)
                .ReceiveChatMessage(chatMessageResponse);

            return Result.Success();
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
                    Worker = new {  jc.Worker.FirstName, jc.Worker.LastName, jc.Worker.ImageProfile },
                    Employer = new { jc.Employer.FirstName, jc.Employer.LastName, jc.Employer.ImageProfile }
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
                    jobConnection.Employer.ImageProfile)
                : new OtherParticipantResponse(
                    jobConnection.WorkerId,
                    $"{jobConnection.Worker.FirstName} {jobConnection.Worker.LastName}",
                    jobConnection.Worker.ImageProfile);



            // Retrieve messages for this job connection
            var messages = await _context.Messages
                .Where(m => m.JobConnectionId == jobConnectionId)
                .OrderBy(m => m.SentAt)
                .Select(m => new ChatMessageResponse(
                    m.Id,
                    m.Content,
                    m.SentAt,
                    m.IsRead,
                    m.ReadAt,
                    m.SenderId == userId
                ))
                .ToListAsync(cancellationToken);



            var response = new ChatResponse(
                jobConnectionId,
                otherParticipant,
                messages
            );

            _logger.LogInformation("User {UserId} successfully loaded chat for job connection {JobConnectionId} with {MessageCount} messages", 
                userId, jobConnectionId, messages.Count);

            return Result.Success(response);
        }

        private string GetReceiverId(JobConnection jobConnection, string senderId)
        {
            return jobConnection.WorkerId == senderId ? jobConnection.EmployerId : jobConnection.WorkerId;
        }
    }

}
