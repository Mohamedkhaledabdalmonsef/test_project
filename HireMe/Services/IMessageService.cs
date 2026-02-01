using HireMe.Contracts.Message.Requests;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Models;
using HireMe.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services
{
    public interface IMessageService
    {
        Task<Result> SendMessageAsync(string senderId, SendMessageRequest request, CancellationToken cancellationToken = default);
    }

    public class MessageService : IMessageService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<MessageService> _logger;

        public MessageService(AppDbContext context, ILogger<MessageService> logger)
        {
            _context = context;
            _logger = logger;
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

            return Result.Success();
        }
    }
}
