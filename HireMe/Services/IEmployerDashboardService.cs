using HireMe.Consts;
using HireMe.Contracts.EmployerDashboard.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Models;
using HireMe.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services
{
    public interface IEmployerDashboardService
    {
        Task<Result<JobAnalyticsResponse>> GetJobAnalyticsAsync(string employerId, int jobId, CancellationToken cancellationToken = default);
        Task<Result<IEnumerable<RecentJobsSummaryResponse>>> GetRecentJobsAsync(string employerId, CancellationToken cancellationToken = default);
        Task<Result<EmployerDashboardResponse>> GetEmployerDashboardAsync(string employerId, CancellationToken cancellationToken = default);
        Task<Result<EmployerDashboardQuestionsResponse>> GetEmployerQuestionsAsync(string employerId, int jobId, bool? hasAnswer, CancellationToken cancellationToken = default);
        Task<Result<IEnumerable<EmployerApplicationReviewResponse>>> GetApplicationsForEmployerReviewAsync(string employerId, int jobId, CancellationToken cancellationToken = default);
    }

    public class EmployerDashboardService : IEmployerDashboardService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<EmployerDashboardService> _logger;

        public EmployerDashboardService(AppDbContext context, ILogger<EmployerDashboardService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<Result<JobAnalyticsResponse>> GetJobAnalyticsAsync(string employerId, int jobId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Starting analytics aggregation for job {JobId} by employer {EmployerId}", jobId, employerId);

            var job = await _context.Jobs
                .Where(j => j.Id == jobId)
                .Select(j => new { j.Id, j.EmployerId, j.Status })
                .FirstOrDefaultAsync(cancellationToken);

            if (job is null)
            {
                _logger.LogWarning("Analytics failed: Job with ID {JobId} not found", jobId);
                return Result.Failure<JobAnalyticsResponse>(JobErrors.JobNotFound);
            }

            if (job.EmployerId != employerId)
            {
                _logger.LogWarning("Analytics failed: Employer {EmployerId} does not own job {JobId}", employerId, jobId);
                return Result.Failure<JobAnalyticsResponse>(ApplicationErrors.JobNotOwnedByEmployer);
            }

            // Single query with projection and aggregation
            var analytics = await _context.Applications
                .AsNoTracking()
                .Where(a => a.JobId == jobId)
                .GroupBy(a => a.JobId)
                .Select(g => new
                {
                    TotalApplications = g.Count(),
                    AppliedCount = g.Count(a => a.Status == ApplicationStatus.Applied),
                    RejectedCount = g.Count(a => a.Status == ApplicationStatus.Rejected),
                    WithdrawnCount = g.Count(a => a.Status == ApplicationStatus.Withdrawn),
                    AcceptedAtAnotherJobCount = g.Count(a => a.Status == ApplicationStatus.WorkerAcceptedAtAnotherJob),
                    LastApplicationAt = g.Max(a => (DateTime?)a.CreatedAt)
                })
                .FirstOrDefaultAsync(cancellationToken);

            // Separate query for unanswered questions
            var unansweredQuestions = await _context.Questions
                .AsNoTracking()
                .Where(q => q.JobId == jobId && q.Answer == null)
                .CountAsync(cancellationToken);

            var response = new JobAnalyticsResponse
            {
                JobId = jobId,
                JobStatus = job.Status.ToString(),
                NumberOfApplications = analytics?.TotalApplications ?? 0,
                LastApplicationAt = analytics?.LastApplicationAt,
                AppliedApplications = analytics?.AppliedCount ?? 0,
                RejectedApplications = analytics?.RejectedCount ?? 0,
                WithdrawnApplications = analytics?.WithdrawnCount ?? 0,
                AcceptedAtAnotherJobApplications = analytics?.AcceptedAtAnotherJobCount ?? 0,
                UnansweredQuestions = unansweredQuestions
            };

            _logger.LogInformation("Analytics aggregation completed for job {JobId}", jobId);
            return Result.Success(response);
        }

        public async Task<Result<IEnumerable<RecentJobsSummaryResponse>>> GetRecentJobsAsync(string employerId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Fetching recent 5 jobs for employer {EmployerId}", employerId);

            var recentJobs = await _context.Jobs
                .AsNoTracking()
                .Where(j => j.EmployerId == employerId)
                .OrderByDescending(j => j.CreatedAt)
                .Take(5)
                .Select(j => new RecentJobsSummaryResponse
                {
                    Id = j.Id,
                    JobTitle = j.JobTitle,
                    Governorate = j.Governorate!.NameArabic,
                    Salary = j.Salary,
                    WorkingDaysPerWeek = j.WorkingDaysPerWeek,
                    WorkingHoursPerDay = j.WorkingHoursPerDay,
                    NumberOfQuestions = j.Questions!.Count,
                    NumberOfApplications = j.Applications!.Count,
                    JobStatus = j.Status.ToString(),
                    CreatedAt = j.CreatedAt,
                    CanUpdate = !j.Applications!.Any(a => a.Status == ApplicationStatus.Applied)
                })
                .ToListAsync(cancellationToken);
                

            _logger.LogInformation("Retrieved {Count} recent jobs for employer {EmployerId}", recentJobs.Count, employerId);
            return Result.Success<IEnumerable<RecentJobsSummaryResponse>>(recentJobs);
        }

        public async Task<Result<EmployerDashboardResponse>> GetEmployerDashboardAsync(string employerId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Fetching dashboard for employer {EmployerId}", employerId);

            // Get published jobs with pending applications and unanswered questions
            var publishedJobs = await _context.Jobs
                .AsNoTracking()
                .Where(j => j.EmployerId == employerId && j.Status == JobStatus.Published)
                .OrderByDescending(j => j.CreatedAt)
                .Select(j => new PublishedJobCardResponse
                {
                    Id = j.Id,
                    JobTitle = j.JobTitle,
                    PendingApplications = j.Applications!.Count(a => a.Status == ApplicationStatus.Applied),
                    UnansweredQuestions = j.Questions!.Count(q => q.Answer == null)
                })
                .ToListAsync(cancellationToken);

            var response = new EmployerDashboardResponse
            {
                PublishedJobs = publishedJobs
            };

            _logger.LogInformation("Retrieved {JobCount} published jobs for employer {EmployerId}", 
                publishedJobs.Count, employerId);

            return Result.Success(response);
        }

        public async Task<Result<EmployerDashboardQuestionsResponse>> GetEmployerQuestionsAsync(string employerId, int jobId, bool? hasAnswer, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Fetching questions for EmployerId: {EmployerId}, JobId: {JobId}, HasAnswer filter: {HasAnswer}", employerId, jobId, hasAnswer);

            // Verify job ownership
            var jobExists = await _context.Jobs
                .AnyAsync(j => j.Id == jobId && j.EmployerId == employerId, cancellationToken);

            if (!jobExists)
            {
                _logger.LogWarning("Job {JobId} not found or does not belong to employer {EmployerId}", jobId, employerId);
                return Result.Failure<EmployerDashboardQuestionsResponse>(JobErrors.JobNotFound);
            }

            // Build query for questions on the specific job
            var questionsQuery = _context.Questions
                .Where(q => q.JobId == jobId);

            // Apply hasAnswer filter if specified
            if (hasAnswer.HasValue)
            {
                if (hasAnswer.Value)
                {
                    // Questions with answers (not deleted)
                    questionsQuery = questionsQuery.Where(q => q.Answer != null && q.Answer.IsDeleted == false);
                }
                else
                {
                    // Questions without answers (or with deleted answers)
                    questionsQuery = questionsQuery.Where(q => q.Answer == null || q.Answer.IsDeleted == true);
                }
            }

            // Get questions with worker and answer details
            var questions = await questionsQuery
                .OrderByDescending(q => q.CreatedAt)
                .Select(q => new EmployerDashboardQuestionItemResponse
                {
                    Worker = new WorkerDashboardSummaryResponse
                    {
                        Id = q.Worker!.Id,
                        Name = q.Worker.FirstName + " " + q.Worker.LastName,
                        ImageUrl = string.IsNullOrEmpty(q.Worker.ImageProfile) ? null : ImageProfileSettings.GetImageProfileUrl(q.Worker.ImageProfile)
                    },
                    Question = new QuestionDashboardItemResponse
                    {
                        Id = q.Id,
                        Title = q.QuestionText,
                        CreatedAt = q.CreatedAt,
                        IsUpdated = q.UpdatedAt != null
                    },
                    Answer = q.Answer != null && !q.Answer.IsDeleted ? new AnswerDashboardItemResponse
                    {
                        Id = q.Answer.Id,
                        Text = q.Answer.AnswerText,
                        CreatedAt = q.Answer.CreatedAt,
                        IsUpdated = q.Answer.UpdatedAt != null
                    } : null
                })
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var totalQuestions = questions.Count;

            _logger.LogInformation("Retrieved {Count} questions for EmployerId: {EmployerId}, JobId: {JobId}, HasAnswer: {HasAnswer}", 
                totalQuestions, employerId, jobId, hasAnswer);

            var response = new EmployerDashboardQuestionsResponse
            {
                TotalQuestions = totalQuestions,
                Items = questions
            };

            return Result.Success(response);
        }

        public async Task<Result<IEnumerable<EmployerApplicationReviewResponse>>> GetApplicationsForEmployerReviewAsync(string employerId, int jobId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving all applications for job {JobId} by employer {EmployerId}", jobId, employerId);

            // Verify job ownership
            var jobExists = await _context.Jobs
                .AnyAsync(j => j.Id == jobId && j.EmployerId == employerId, cancellationToken);

            if (!jobExists)
            {
                _logger.LogWarning("Job {JobId} not found or does not belong to employer {EmployerId}", jobId, employerId);
                return Result.Failure<IEnumerable<EmployerApplicationReviewResponse>>(JobErrors.JobNotFound);
            }

            var applications = await _context.Applications
                .AsNoTracking()
                .Where(a => a.JobId == jobId)
                .OrderByDescending(a => a.CreatedAt)
                .Select(a => new EmployerApplicationReviewResponse
                {
                    ApplicationId = a.Id,
                    Message = a.Message,
                    Status = a.Status,
                    CreatedAt = a.CreatedAt,
                    UpdatedAt = a.UpdatedAt,
                    StatusChangedAt = a.StatusChangedAt,
                    Worker = new WorkerDetailForEmployerResponse
                    {
                        WorkerId = a.Worker!.Id,
                        FullName = $"{a.Worker.FirstName} {a.Worker.LastName}",
                        ImageUrl = string.IsNullOrEmpty(a.Worker.ImageProfile) 
                            ? null 
                            : ImageProfileSettings.GetImageProfileUrl(a.Worker.ImageProfile),
                        AverageRating = a.Worker.AverageRating,
                        TotalRatingsCount = a.Worker.TotalRatingsCount,
                    }
                })
                .ToListAsync(cancellationToken);

            _logger.LogInformation("Retrieved {Count} applications for job {JobId}", applications.Count, jobId);
            return Result.Success<IEnumerable<EmployerApplicationReviewResponse>>(applications);
        }
    }
}
