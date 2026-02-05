using HireMe.Contracts.Feedback;
using HireMe.Contracts.Feedback.Requests;
using HireMe.Contracts.Feedback.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services
{
    public interface IFeedbackService
    {
        Task<Result> AddFeedbackAsync(string fromUserId, AddFeedbackRequest request, CancellationToken cancellationToken = default);
        Task<Result<FeedbackResponse>> GetMyFeedbackAsync(string userId, int jobConnectionId, CancellationToken cancellationToken = default);
        Task<Result> UpdateFeedbackAsync(string userId, UpdateFeedbackRequest request, CancellationToken cancellationToken = default);
        Task<Result> DeleteFeedbackAsync(string userId, int jobConnectionId, CancellationToken cancellationToken = default);
        Task<Result<List<ReceivedFeedbackResponse>>> GetReceivedFeedbacksAsync(string userId, CancellationToken cancellationToken = default);
    }

    public class FeedbackService : IFeedbackService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<FeedbackService> _logger;

        public FeedbackService(AppDbContext context, ILogger<FeedbackService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<Result> AddFeedbackAsync(string fromUserId, AddFeedbackRequest request, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Starting feedback creation for JobConnection {JobConnectionId} by user {FromUserId}", request.JobConnectionId, fromUserId);

            // Get the job connection with employer and worker info
            var jobConnection = await _context.JobConnections
                .FirstOrDefaultAsync(jc => jc.Id == request.JobConnectionId, cancellationToken);

            if (jobConnection is null)
            {
                _logger.LogWarning("Feedback creation failed: JobConnection {JobConnectionId} not found", request.JobConnectionId);
                return Result.Failure(FeedbackErrors.JobConnectionNotFound);
            }

            // Check if interaction period has ended
            if (DateTime.UtcNow >= jobConnection.InteractionEndDate)
            {
                _logger.LogWarning("Feedback creation failed: Interaction period for JobConnection {JobConnectionId} has ended", request.JobConnectionId);
                return Result.Failure(FeedbackErrors.InteractionPeriodEnded);
            }

            // Verify user is part of this connection
            if (jobConnection.EmployerId != fromUserId && jobConnection.WorkerId != fromUserId)
            {
                _logger.LogWarning("Feedback creation failed: User {FromUserId} is not part of JobConnection {JobConnectionId}", fromUserId, request.JobConnectionId);
                return Result.Failure(FeedbackErrors.NotPartOfConnection);
            }



            // Determine who is receiving the feedback
            string toUserId = jobConnection.EmployerId == fromUserId 
                ? jobConnection.WorkerId 
                : jobConnection.EmployerId;

            // Check if user already submitted feedback for this connection
            var existingFeedback = await _context.Feedbacks
                .AnyAsync(f => f.JobConnectionId == request.JobConnectionId && f.FromUserId == fromUserId, cancellationToken);

            if (existingFeedback)
            {
                _logger.LogWarning("Feedback creation failed: User {FromUserId} has already submitted feedback for JobConnection {JobConnectionId}", fromUserId, request.JobConnectionId);
                return Result.Failure(FeedbackErrors.FeedbackAlreadyExists);
            }

            // Create the feedback
            var feedback = new Models.Feedback
            {
                JobConnectionId = request.JobConnectionId,
                FromUserId = fromUserId,
                ToUserId = toUserId,
                Rating = request.Rating,
                Message = request.Message,
                IsVisible = false // Will be set to true by background job
            };

            await _context.Feedbacks.AddAsync(feedback, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Feedback created successfully with ID {FeedbackId} for JobConnection {JobConnectionId}", feedback.Id, request.JobConnectionId);

            return Result.Success();
        }

        public async Task<Result<FeedbackResponse>> GetMyFeedbackAsync(string userId, int jobConnectionId, CancellationToken cancellationToken = default)
            {
                _logger.LogInformation("Retrieving feedback for user {UserId} and JobConnection {JobConnectionId}", userId, jobConnectionId);

                // Verify the job connection exists
                var jobConnection = await _context.JobConnections
                    .FirstOrDefaultAsync(jc => jc.Id == jobConnectionId, cancellationToken);

                if (jobConnection is null)
                {
                    _logger.LogWarning("Feedback retrieval failed: JobConnection {JobConnectionId} not found", jobConnectionId);
                    return Result.Failure<FeedbackResponse>(FeedbackErrors.JobConnectionNotFound);
                }

                // Verify user is part of this connection
                if (jobConnection.EmployerId != userId && jobConnection.WorkerId != userId)
                {
                    _logger.LogWarning("Feedback retrieval failed: User {UserId} is not part of JobConnection {JobConnectionId}", userId, jobConnectionId);
                    return Result.Failure<FeedbackResponse>(FeedbackErrors.NotPartOfConnection);
                }

                // Get user's feedback for this job connection
                var feedback = await _context.Feedbacks
                    .Where(f => f.JobConnectionId == jobConnectionId && f.FromUserId == userId)
                    .Select(f => new FeedbackResponse(
                        f.Id,
                        f.JobConnectionId,
                        f.ToUserId,
                        f.Rating,
                        f.Message,
                        f.CreatedAt
                    ))
                    .FirstOrDefaultAsync(cancellationToken);

                if (feedback is null)
                {
                    _logger.LogWarning("Feedback not found for user {UserId} and JobConnection {JobConnectionId}", userId, jobConnectionId);
                    return Result.Failure<FeedbackResponse>(FeedbackErrors.FeedbackNotFound);
                }

                _logger.LogInformation("Feedback retrieved successfully for user {UserId} and JobConnection {JobConnectionId}", userId, jobConnectionId);
                return Result.Success(feedback);
            }

        public async Task<Result> UpdateFeedbackAsync(string userId, UpdateFeedbackRequest request, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Updating feedback for user {UserId} and JobConnection {JobConnectionId}", userId, request.JobConnectionId);

            // Get the feedback with job connection info
            var feedback = await _context.Feedbacks
                .Include(f => f.JobConnection)
                .FirstOrDefaultAsync(f => f.JobConnectionId == request.JobConnectionId && f.FromUserId == userId, cancellationToken);

            if (feedback is null)
            {
                _logger.LogWarning("Feedback update failed: Feedback not found for user {UserId} and JobConnection {JobConnectionId}", userId, request.JobConnectionId);
                return Result.Failure(FeedbackErrors.FeedbackNotFound);
            }

            // Check if feedback is already visible
            if (feedback.IsVisible)
            {
                _logger.LogWarning("Feedback update failed: Feedback {FeedbackId} is already visible", feedback.Id);
                return Result.Failure(FeedbackErrors.FeedbackAlreadyVisible);
            }

            // Check if interaction period has ended
            if (DateTime.UtcNow >= feedback.JobConnection!.InteractionEndDate)
            {
                _logger.LogWarning("Feedback update failed: Interaction period for JobConnection {JobConnectionId} has ended", request.JobConnectionId);
                return Result.Failure(FeedbackErrors.InteractionPeriodEnded);
            }

            // Update feedback
            feedback.Rating = request.Rating;
            feedback.Message = request.Message;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Feedback {FeedbackId} updated successfully for JobConnection {JobConnectionId}", feedback.Id, request.JobConnectionId);
            return Result.Success();
        }

        public async Task<Result> DeleteFeedbackAsync(string userId, int jobConnectionId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Deleting feedback for user {UserId} and JobConnection {JobConnectionId}", userId, jobConnectionId);

            // Get the feedback with job connection info
            var feedback = await _context.Feedbacks
                .Include(f => f.JobConnection)
                .FirstOrDefaultAsync(f => f.JobConnectionId == jobConnectionId && f.FromUserId == userId, cancellationToken);

            if (feedback is null)
            {
                _logger.LogWarning("Feedback deletion failed: Feedback not found for user {UserId} and JobConnection {JobConnectionId}", userId, jobConnectionId);
                return Result.Failure(FeedbackErrors.FeedbackNotFound);
            }

            // Check if feedback is already visible
            if (feedback.IsVisible)
            {
                _logger.LogWarning("Feedback deletion failed: Feedback {FeedbackId} is already visible", feedback.Id);
                return Result.Failure(FeedbackErrors.FeedbackAlreadyVisible);
            }

            // Check if interaction period has ended
            if (DateTime.UtcNow >= feedback.JobConnection!.InteractionEndDate)
            {
                _logger.LogWarning("Feedback deletion failed: Interaction period for JobConnection {JobConnectionId} has ended", jobConnectionId);
                return Result.Failure(FeedbackErrors.InteractionPeriodEnded);
            }

            // Delete feedback
            feedback.IsDeleted = true;
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Feedback {FeedbackId} deleted successfully for JobConnection {JobConnectionId}", feedback.Id, jobConnectionId);
            return Result.Success();
        }

        public async Task<Result<List<ReceivedFeedbackResponse>>> GetReceivedFeedbacksAsync(string userId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving received feedbacks for user {UserId}", userId);

            // Get all visible feedbacks received by the user
            var receivedFeedbacks = await _context.Feedbacks
                .Include(f => f.FromUser)
                .Where(f => f.ToUserId == userId && f.IsVisible)
                .OrderByDescending(f => f.CreatedAt)
                .Select(f => new ReceivedFeedbackResponse(
                    f.Id,
                    f.JobConnectionId,
                    f.Rating,
                    f.Message,
                    f.CreatedAt,
                    new FromUserInfo(
                        f.FromUser!.Id,
                        f.FromUser.FirstName + " " + f.FromUser.LastName,
                        f.FromUser.ImageProfile
                    )
                ))
                .ToListAsync(cancellationToken);

            _logger.LogInformation("Retrieved {Count} received feedbacks for user {UserId}", receivedFeedbacks.Count, userId);
            return Result.Success(receivedFeedbacks);
        }
    }
}