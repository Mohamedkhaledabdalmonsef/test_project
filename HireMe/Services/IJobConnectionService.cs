using HireMe.Consts;
using HireMe.Contracts.JobConnection.Responses;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Persistence;
using HireMe.SeedingData;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services
{
    public interface IJobConnectionService
    {
        Task<Result> CancelJobConnectionAsync(string userId, int jobConnectionId, IEnumerable<string> userRoles, CancellationToken cancellationToken = default);
        Task<Result<List<Contracts.JobConnection.Responses.StillWorkingConnectionResponse>>> GetStillWorkingConnectionsAsync(string userId, IEnumerable<string> userRoles, CancellationToken cancellationToken = default);
    }

    public class JobConnectionService : IJobConnectionService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<JobConnectionService> _logger;
        private readonly INotificationService _notificationService;

        public JobConnectionService(
            AppDbContext context, 
            ILogger<JobConnectionService> logger,
            INotificationService notificationService)
        {
            _context = context;
            _logger = logger;
            _notificationService = notificationService;
        }
        
        // (Done) TODO : send notification to another user when a job connection is cancelled and tell him that can report if necessary and write a feedback about the other party
        public async Task<Result> CancelJobConnectionAsync(string userId, int jobConnectionId, IEnumerable<string> userRoles, CancellationToken cancellationToken = default)
        {
            // Determine UserType from roles
            var userType = GetUserTypeFromRoles(userRoles);
            
            if (userType == UserType.UnDefined)
            {
                _logger.LogWarning("User {UserId} has undefined user type", userId);
                return Result.Failure(CustomErrors.JobConnectionErrors.UnauthorizedCancellation);
            }
            
            _logger.LogInformation("User {UserId} attempting to cancel job connection {JobConnectionId} as {UserType}", userId, jobConnectionId, userType);

            // Retrieve the job connection with related job
            var jobConnection = await _context.JobConnections
                .Include(jc => jc.Job)
                .FirstOrDefaultAsync(jc => jc.Id == jobConnectionId, cancellationToken);

            if (jobConnection is null)
            {
                _logger.LogWarning("Job connection {JobConnectionId} not found", jobConnectionId);
                return Result.Failure(CustomErrors.JobConnectionErrors.JobConnectionNotFound);
            }

            // Check if status is Active
            if (jobConnection.Status != JobConnectionStatus.Active)
            {
                _logger.LogWarning("Job connection {JobConnectionId} is not active (Status: {Status})", jobConnectionId, jobConnection.Status);
                return Result.Failure(CustomErrors.JobConnectionErrors.JobConnectionNotActive);
            }

            // Verify user has permission to cancel (is either the worker or employer)
            bool isAuthorized = userType switch
            {
                UserType.Worker => jobConnection.WorkerId == userId,
                UserType.Employer => jobConnection.EmployerId == userId,
                _ => false
            };

            if (!isAuthorized)
            {
                _logger.LogWarning("User {UserId} is not authorized to cancel job connection {JobConnectionId}", userId, jobConnectionId);
                return Result.Failure(CustomErrors.JobConnectionErrors.UnauthorizedCancellation);
            }

            // Update job connection status based on who is cancelling
            jobConnection.Status = userType == UserType.Worker 
                ? JobConnectionStatus.CancelledByWorker 
                : JobConnectionStatus.CancelledByEmployer;
            
            jobConnection.CancelledAt = DateTime.UtcNow;

            // Update job status to Cancelled
            if (jobConnection.Job != null)
            {
                jobConnection.Job.Status = JobStatus.Cancelled;
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Successfully cancelled job connection {JobConnectionId} by {UserType}. Job {JobId} status updated to Cancelled.", 
                jobConnectionId, userType, jobConnection.JobId);
            
            // Send notification to the other party
            var recipientId = userType == UserType.Worker ? jobConnection.EmployerId : jobConnection.WorkerId;
            var cancellerRole = userType == UserType.Worker ? "عامل" : "صاحب العمل";
            
             await _notificationService.SendNotificationAsync(
                recipientId,
                NotificationType.JobConnectionCancelled,
                "تم إلغاء الاتصال الوظيفي",
                $"قام {cancellerRole} بإلغاء الاتصال الوظيفي. يمكنك تقديم تقرير عن تجربتك.",
                jobConnectionId,
                new Dictionary<string, string> 
                { 
                    { "jobConnectionId", jobConnectionId.ToString() },
                    { "jobId", jobConnection.JobId.ToString() }
                });

            return Result.Success();
        }

        private UserType GetUserTypeFromRoles(IEnumerable<string> roles)
        {
            if (roles.Contains(DefaultRoles.Worker))
            {
                return UserType.Worker;
            }
            else if (roles.Contains(DefaultRoles.Employer))
            {
                return UserType.Employer;
            }
            
            return UserType.UnDefined;
        }

        public async Task<Result<List<StillWorkingConnectionResponse>>> GetStillWorkingConnectionsAsync(string userId, IEnumerable<string> userRoles, CancellationToken cancellationToken = default)
        {
            var userType = GetUserTypeFromRoles(userRoles);

            if (userType == UserType.UnDefined)
            {
                _logger.LogWarning("User {UserId} has undefined user type", userId);
                return Result.Failure<List<StillWorkingConnectionResponse>>(CustomErrors.JobConnectionErrors.UnauthorizedCancellation);
            }

            _logger.LogInformation("User {UserId} retrieving still-working connections as {UserType}", userId, userType);

            var now = DateTime.UtcNow;

            var query = _context.JobConnections
                .Where(jc => jc.InteractionEndDate > now);

            // Scope by participant based on user type
            query = userType switch
            {
                UserType.Worker => query.Where(jc => jc.WorkerId == userId),
                UserType.Employer => query.Where(jc => jc.EmployerId == userId),
                _ => query
            };

            var results = await query
                .OrderByDescending(jc => jc.CreatedAt)
                .Select(jc => new StillWorkingConnectionResponse
                {
                    Id = jc.Id,
                    JobTitle = jc.Job!.JobTitle,
                    StartedAt = jc.CreatedAt,
                    InteractionEndDate = jc.InteractionEndDate,
                    Status = jc.Status.ToString(),
                    Person = new PersonInfoResponse
                    {
                        Id = userType == UserType.Worker ? jc.EmployerId : jc.WorkerId,
                        FullName = userType == UserType.Worker 
                            ? (jc.Employer!.FirstName + " " + jc.Employer!.LastName)
                            : (jc.Worker!.FirstName + " " + jc.Worker!.LastName),
                        ImageUrl = userType == UserType.Worker 
                            ? (string.IsNullOrEmpty(jc.Employer!.ImageProfile) ? null : ImageProfileSettings.GetImageProfileUrl(jc.Employer.ImageProfile))
                            : (string.IsNullOrEmpty(jc.Worker!.ImageProfile) ? null : ImageProfileSettings.GetImageProfileUrl(jc.Worker.ImageProfile))
                    },
                    CanChat = jc.Status == JobConnectionStatus.Active && jc.InteractionEndDate > now,
                    CanFeedback = jc.InteractionEndDate > now,
                    CanReport = jc.InteractionEndDate > now
                })
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            _logger.LogInformation("Successfully retrieved {Count} still-working connections for user {UserId} as {UserType}", results.Count, userId, userType);

            return Result.Success(results);
        }
    }
}
