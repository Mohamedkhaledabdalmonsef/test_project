using Hangfire.Common;
using HireMe.Consts;
using HireMe.Contracts.JobConnection.Responses;
using HireMe.Contracts.WorkerDashboard;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HireMe.Services;

public interface IWorkerDashboardService
{
    /// <summary>
    /// Gets the worker dashboard with statistics or active job connection.
    /// </summary>
    /// <param name="workerId">The ID of the worker.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A Result containing WorkerDashboardResponse with one of three modes:
    /// - active: Worker has an active job connection (Applications and Questions are null)
    /// - search: Worker is job searching with application/question activity
    /// - empty: Worker has no activity (Applications and Questions show zero counts)
    /// </returns>
    /// <example>
    /// Active Mode Response:
    /// {
    ///   "mode": "active",
    ///   "activeConnection": { "id": 123, "jobTitle": "Software Developer", ... },
    ///   "applications": null,
    ///   "questions": null
    /// }
    /// 
    /// Search Mode Response:
    /// {
    ///   "mode": "search",
    ///   "activeConnection": null,
    ///   "applications": { "total": 5, "pending": 3, "rejected": 2, ... },
    ///   "questions": { "answeredQuestions": 2, "unansweredQuestions": 1 }
    /// }
    /// 
    /// Empty Mode Response:
    /// {
    ///   "mode": "empty",
    ///   "activeConnection": null,
    ///   "applications": { "total": 0, "pending": 0, ... },
    ///   "questions": { "answeredQuestions": 0, "unansweredQuestions": 0 }
    /// }
    /// </example>
    Task<Result<WorkerDashboardResponse>> GetWorkerDashboardAsync(string workerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all questions asked by the worker with job and answer details.
    /// Filters questions by latest job connection date and optional answer status.
    /// </summary>
    /// <param name="workerId">The ID of the worker.</param>
    /// <param name="hasAnswer">Optional filter: true for answered, false for unanswered, null for all.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A Result containing WorkerDashboardQuestionsResponse with questions, jobs, and answers.</returns>
    Task<Result<WorkerDashboardQuestionsResponse>> GetWorkerQuestionsAsync(string workerId, bool? hasAnswer, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all applications submitted by the worker with job and employer details.
    /// Filters applications to only those created after the latest job connection date.
    /// </summary>
    /// <param name="workerId">The ID of the worker.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A Result containing list of WorkerApplicationReviewResponse with applications and job details.</returns>
    Task<Result<IEnumerable<WorkerApplicationReviewResponse>>> GetApplicationsForWorkerReviewAsync(string workerId, CancellationToken cancellationToken = default);
}

public class WorkerDashboardService : IWorkerDashboardService
{
    private readonly AppDbContext _context;
    private readonly ILogger<WorkerDashboardService> _logger;

    public WorkerDashboardService(AppDbContext context, ILogger<WorkerDashboardService> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Gets the worker dashboard data based on their current status.
    /// </summary>
    /// <remarks>
    /// Business Logic:
    /// 1. If worker has active job connection → Returns "active" mode with connection details
    /// 2. If worker has no active connection → Returns statistics filtered by latest connection date:
    ///    - "search" mode: Worker has applications or questions (job searching)
    ///    - "empty" mode: Worker has no activity (should start applying)
    /// 
    /// Statistics Filtering:
    /// - Only counts applications/questions AFTER the most recent job connection
    /// - This separates current job search from historical employment data
    /// </remarks>
    public async Task<Result<WorkerDashboardResponse>> GetWorkerDashboardAsync(string workerId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Fetching worker dashboard for WorkerId: {WorkerId}", workerId);

        // Validate input
        if (string.IsNullOrWhiteSpace(workerId))
        {
            _logger.LogWarning("Worker dashboard request failed - Invalid WorkerId");
            return Result.Failure<WorkerDashboardResponse>(new Error("WorkerId.Invalid", "Worker ID cannot be empty"));
        }

        // Check for active connection first - if exists, return early without querying statistics
        var activeConnection = await GetActiveJobConnectionAsync(workerId, cancellationToken);

        if (activeConnection != null)
        {
            _logger.LogInformation("Worker {WorkerId} has active connection (JobId: {JobId}). Returning active mode", 
                workerId, activeConnection.Id);

            return Result.Success(new WorkerDashboardResponse
            {
                Mode = WorkerDashboardMode.active.ToString(),
                ActiveConnection = activeConnection,
                Applications = null,
                Questions = null
            });
        }

        _logger.LogInformation("Worker {WorkerId} has no active connection. Fetching statistics", workerId);

        // No active connection - get application and question statistics
        // Get the latest job connection date to filter statistics
        var latestJobConnectionDate = await GetLatestJobConnectionDateAsync(workerId, cancellationToken);

        if (latestJobConnectionDate.HasValue)
        {
            _logger.LogDebug("Latest job connection date for Worker {WorkerId}: {Date}", workerId, latestJobConnectionDate.Value);
        }

        // Execute statistics queries sequentially (EF Core DbContext is not thread-safe)
        var applicationStatistics = await GetApplicationStatisticsAsync(workerId, latestJobConnectionDate, cancellationToken);
        var questionStatistics = await GetQuestionStatisticsAsync(workerId, latestJobConnectionDate, cancellationToken);

        // Determine mode based on whether worker has any activity
        var hasActivity = applicationStatistics.Total > 0 
            || questionStatistics.AnsweredQuestions > 0 
            || questionStatistics.UnansweredQuestions > 0;

        var mode = hasActivity ? WorkerDashboardMode.search : WorkerDashboardMode.empty;

        _logger.LogInformation("Worker {WorkerId} dashboard mode: {Mode}. Applications: {AppTotal}, Questions: {QuestionsTotal}",
            workerId, mode, applicationStatistics.Total, 
            questionStatistics.AnsweredQuestions + questionStatistics.UnansweredQuestions);

        var response = new WorkerDashboardResponse
        {
            Mode = mode.ToString(),
            ActiveConnection = null,
            Applications = applicationStatistics,
            Questions = questionStatistics
        };

        return Result.Success(response);
    }

    /// <summary>
    /// Gets the creation date of the worker's most recent job connection.
    /// Used to filter statistics to only count activity after their last employment.
    /// </summary>
    private async Task<DateTime?> GetLatestJobConnectionDateAsync(string workerId, CancellationToken cancellationToken)
    {
        return await _context.JobConnections
            .AsNoTracking()
            .Where(jc => jc.WorkerId == workerId)
            .OrderByDescending(jc => jc.CreatedAt)
            .Select(jc => jc.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Gets application statistics for the worker.
    /// Filters applications to only count those after the latest job connection date.
    /// </summary>
    /// <param name="latestJobConnectionDate">Date to filter applications. If null, counts all applications.</param>
    /// <returns>Statistics broken down by application status (pending, rejected, closed, etc.).</returns>
    private async Task<ApplicationStatistics> GetApplicationStatisticsAsync(string workerId, DateTime? latestJobConnectionDate, CancellationToken cancellationToken)
    {
        // Filter applications: if worker has a JobConnection, only count applications AFTER the latest connection
        // This separates the current hiring process from historical data
        var applicationsQuery = _context.Applications
            .Where(a => a.WorkerId == workerId);

        if (latestJobConnectionDate.HasValue)
        {
            // Worker has at least one JobConnection - only analyze applications after that date
            applicationsQuery = applicationsQuery.Where(a => a.CreatedAt > latestJobConnectionDate.Value);
        }

        // Calculate statistics in the database using GroupBy
        var statusGroups = await applicationsQuery
            .AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // Extract counts for each status
        var pending = statusGroups.FirstOrDefault(g => g.Status == ApplicationStatus.Applied)?.Count ?? 0;
        var rejected = statusGroups.FirstOrDefault(g => g.Status == ApplicationStatus.Rejected)?.Count ?? 0;
        var closed = statusGroups.FirstOrDefault(g => g.Status == ApplicationStatus.JobClosed)?.Count ?? 0;
        var chooseAnother = statusGroups.FirstOrDefault(g => g.Status == ApplicationStatus.EmployerChooseAnotherWorker)?.Count ?? 0;
        var withdrawn = statusGroups.FirstOrDefault(g => g.Status == ApplicationStatus.Withdrawn)?.Count ?? 0;
        var total = statusGroups.Sum(g => g.Count);

        return new ApplicationStatistics
        {
            Total = total,
            Pending = pending,
            Rejected = rejected,
            Closed = closed,
            ChooseAnotherPerson = chooseAnother,
            Withdrawn = withdrawn
        };
    }

    /// <summary>
    /// Gets question statistics for the worker.
    /// Only counts questions for jobs that are still Published and filters by latest job connection date.
    /// </summary>
    /// <param name="latestJobConnectionDate">Date to filter questions. If null, counts all questions.</param>
    /// <returns>Count of answered and unanswered questions.</returns>
    private async Task<QuestionStatistics> GetQuestionStatisticsAsync(string workerId, DateTime? latestJobConnectionDate, CancellationToken cancellationToken)
    {
        // Get both answered and unanswered question counts in a single query using conditional aggregation
        // Filter by datetime: if worker has JobConnection, only count questions AFTER latest connection
        // Show all questions regardless of job status for better UX
        var questionsQuery = _context.Questions
            .Where(q => q.WorkerId == workerId && !q.Job.IsDeleted);

        if (latestJobConnectionDate.HasValue)
        {
            questionsQuery = questionsQuery.Where(q => q.CreatedAt > latestJobConnectionDate.Value);
        }

        // Use GroupBy with conditional counting to get both statistics in one query
        var questionStats = await questionsQuery
            .AsNoTracking()
            .GroupBy(q => 1)
            .Select(g => new
            {
                Answered = g.Count(q => q.Answer != null),
                Unanswered = g.Count(q => q.Answer == null)
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new QuestionStatistics
        {
            AnsweredQuestions = questionStats?.Answered ?? 0,
            UnansweredQuestions = questionStats?.Unanswered ?? 0
        };
    }

    /// <summary>
    /// Gets the worker's active job connection if one exists.
    /// Active connections prevent workers from applying to other jobs.
    /// </summary>
    /// <returns>Active job connection details or null if no active connection exists.</returns>
    private async Task<StillWorkingConnectionResponse?> GetActiveJobConnectionAsync(string workerId, CancellationToken cancellationToken)
    {
        // Get active job connection if exists (not cancelled, not completed, and still within interaction period)
        var now = DateTime.UtcNow;
        
        return await _context.JobConnections
            .Where(jc => jc.WorkerId == workerId 
                && jc.Status == JobConnectionStatus.Active)
            .Select(jc => new StillWorkingConnectionResponse
            {
                Id = jc.Id,
                JobTitle = jc.Job!.JobTitle,
                StartedAt = jc.CreatedAt,
                InteractionEndDate = jc.InteractionEndDate,
                Status = jc.Status.ToString(),
                Person = new PersonInfoResponse
                {
                    Id = jc.EmployerId,
                    FullName = jc.Employer!.FirstName + " " + jc.Employer!.LastName,
                    ImageUrl = string.IsNullOrEmpty(jc.Employer!.ImageProfile) ? null : ImageProfileSettings.GetImageProfileUrl(jc.Employer.ImageProfile)
                },
                CanChat = jc.Status == JobConnectionStatus.Active && jc.InteractionEndDate > now,
                CanFeedback = jc.InteractionEndDate > now,
                CanReport = jc.InteractionEndDate > now
            })
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Gets all questions asked by the worker with job and answer details.
    /// Filters questions to only those created after the latest job connection date.
    /// Orders questions by most recent first.
    /// </summary>
    public async Task<Result<WorkerDashboardQuestionsResponse>> GetWorkerQuestionsAsync(string workerId, bool? hasAnswer, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Fetching questions for WorkerId: {WorkerId}, HasAnswer filter: {HasAnswer}", workerId, hasAnswer);

        // Get the latest job connection date to filter questions
        var latestJobConnectionDate = await GetLatestJobConnectionDateAsync(workerId, cancellationToken);

        // Build query with filters - show all questions regardless of job status (good UX)
        // Filter out questions where Job is null (orphaned data)
        var questionsQuery = _context.Questions
            .Where(q => q.WorkerId == workerId && q.Job != null);

        // Filter by latest job connection date if exists
        if (latestJobConnectionDate.HasValue)
        {
            questionsQuery = questionsQuery.Where(q => q.CreatedAt > latestJobConnectionDate.Value);
        }
        // Apply hasAnswer filter if specified
        if (hasAnswer.HasValue)
        {
            if (hasAnswer.Value)
            {
                questionsQuery = questionsQuery.Where(q => q.Answer != null && q.Answer.IsDeleted == false);
            }
            else
            {
                questionsQuery = questionsQuery.Where(q => q.Answer == null || q.Answer.IsDeleted == true);
            }
        }




        // Get questions with job and answer details
        var questions = await questionsQuery
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new WorkerDashboardQuestionItemResponse
            {
                Job = new JobDashboardSummaryResponse
                {
                    Id = q.Job!.Id,
                    Title = q.Job.JobTitle,
                    Salary = q.Job.Salary,
                    Status = q.Job.Status.ToString(),
                    CreatedAt = q.Job.CreatedAt,
                    IsUpdated = q.Job.UpdatedAt != null
                },
                Question = new QuestionDashboardSummaryResponse
                {
                    Id = q.Id,
                    Title = q.QuestionText,
                    CreatedAt = q.CreatedAt,
                    IsUpdated = q.UpdatedAt != null
                },
                Answer = q.Answer != null && !q.Answer.IsDeleted ? new AnswerDashboardSummaryResponse
                {
                    Id = q.Answer.Id,
                    Text = q.Answer.AnswerText,
                    CreatedAt = q.Answer.CreatedAt,
                    IsUpdated = q.Answer.UpdatedAt != null
                } : null,
                Actions = new QuestionsActionResponse
                {
                    canUpdate = (q.Answer == null || q.Answer.IsDeleted) && q.Job != null && q.Job.Status == JobStatus.Published,
                    canDelete = (q.Answer == null || q.Answer.IsDeleted) && q.Job != null && q.Job.Status == JobStatus.Published
                }
            })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var totalQuestions = questions.Count;

        _logger.LogInformation("Retrieved {Count} questions for WorkerId: {WorkerId}, HasAnswer: {HasAnswer}", 
            totalQuestions, workerId, hasAnswer);

        var response = new WorkerDashboardQuestionsResponse
        {
            totalQuestions = totalQuestions,
            items = questions
        };

        return Result.Success(response);
    }

    /// <summary>
    /// Gets all applications submitted by the worker with job and employer details.
    /// Filters applications to only those created after the latest job connection date.
    /// This ensures we only show applications from the current job search cycle.
    /// </summary>
    public async Task<Result<IEnumerable<WorkerApplicationReviewResponse>>> GetApplicationsForWorkerReviewAsync(string workerId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Retrieving all applications for worker {WorkerId}", workerId);

        // Get the latest job connection date to filter applications
        var latestJobConnectionDate = await GetLatestJobConnectionDateAsync(workerId, cancellationToken);

        if (latestJobConnectionDate.HasValue)
        {
            _logger.LogDebug("Filtering applications after latest job connection date: {Date}", latestJobConnectionDate.Value);
        }

        // Build query for applications
        var applicationsQuery = _context.Applications
            .AsNoTracking()
            .Where(a => a.WorkerId == workerId);

        // Filter by latest job connection date if exists
        if (latestJobConnectionDate.HasValue)
        {
            applicationsQuery = applicationsQuery.Where(a => a.CreatedAt > latestJobConnectionDate.Value);
        }

        var applications = await applicationsQuery
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new WorkerApplicationReviewResponse
            {
                ApplicationId = a.Id,
                Message = a.Message,
                Status = a.Status,
                CreatedAt = a.CreatedAt,
                UpdatedAt = a.UpdatedAt,
                StatusChangedAt = a.StatusChangedAt,
                Job = new JobDetailForWorkerResponse
                {
                    JobId = a.Job!.Id,
                    JobTitle = a.Job.JobTitle,
                    Salary = a.Job.Salary,
                    GovernorateName = a.Job.Governorate!.NameArabic,
                    WorkingHoursPerDay = a.Job.WorkingHoursPerDay,
                    WorkingDaysPerWeek = a.Job.WorkingDaysPerWeek
                }
            })
            .ToListAsync(cancellationToken);

        _logger.LogInformation("Retrieved {Count} applications for worker {WorkerId}", applications.Count, workerId);
        return Result.Success<IEnumerable<WorkerApplicationReviewResponse>>(applications);
    }
}
