using Hangfire;
using HireMe.BackgroundJobs;
using HireMe.Consts;
using HireMe.Contracts.Report;
using HireMe.Contracts.Report.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Models;
using HireMe.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services;

public interface IReportService
{
    Task<Result> CreateReportAsync(string reporterId, CreateReportRequest request, CancellationToken cancellationToken = default);
    Task<Result<ReportDetailsResponse>> GetReportByIdAsync(string userId, int reportId, CancellationToken cancellationToken = default);
}

public class ReportService : IReportService
{
    private readonly AppDbContext _context;
    private readonly ILogger<ReportService> _logger;

    public ReportService(AppDbContext context, ILogger<ReportService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<Result> CreateReportAsync(
        string reporterId, 
        CreateReportRequest request, 
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "User {ReporterId} creating report for {TargetType} ID {TargetId}",
            reporterId, request.TargetType, request.TargetId
        );

        // Check if user has already reported this content
        var existingReport = await _context.Reports
            .AsNoTracking()
            .AnyAsync(r => r.ReporterId == reporterId 
                        && r.TargetType == request.TargetType 
                        && r.TargetId == request.TargetId, 
                      cancellationToken);

        if (existingReport)
        {
            _logger.LogWarning(
                "User {ReporterId} already reported {TargetType} ID {TargetId}",
                reporterId, request.TargetType, request.TargetId
            );
            return Result.Failure(ReportErrors.DuplicateReport);
        }

        // Validate target exists and fetch content
        var contentResult = await GetTargetContentAsync(reporterId, request.TargetType, request.TargetId, cancellationToken);
        if (!contentResult.IsSuccess)
        {
            _logger.LogWarning(
                "Target {TargetType} ID {TargetId} not found",
                request.TargetType, request.TargetId
            );
            return Result.Failure(contentResult.Error);
        }

        var (content, reportedId) = contentResult.Value;

        // Validate content length (minimum 3 characters)
        var trimmedContent = content.Trim();
        if (trimmedContent.Length < 3)
        {
            _logger.LogWarning(
                "Content too short for {TargetType} ID {TargetId}. Length: {Length}",
                request.TargetType, request.TargetId, trimmedContent.Length
            );
            return Result.Failure(ReportErrors.ContentTooShort);
        }

        // Create the report with content snapshot
        var report = new Report
        {
            ReporterId = reporterId,
            ReportedId = reportedId,
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            ReportedContent = content,
            Status = ReportStatus.Pending
        };

        await _context.Reports.AddAsync(report, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Report {ReportId} created successfully", report.Id);

        // Trigger immediate moderation job for this report
        BackgroundJob.Enqueue<IReportModerationBackgroundJob>(
            job => job.ProcessReportAsync(report.Id, CancellationToken.None));

        return Result.Success();
    }

    private async Task<Result<(string content, string reportedId)>> GetTargetContentAsync(
        string reporterId,
        TargetType targetType, 
        int targetId, 
        CancellationToken cancellationToken)
    {
        return targetType switch
        {
            TargetType.Job => await GetJobContentAsync(reporterId, targetId, cancellationToken),
            TargetType.ChatMessage => await GetMessageContentAsync(reporterId, targetId, cancellationToken),
            TargetType.Question => await GetQuestionContentAsync(reporterId, targetId, cancellationToken),
            TargetType.Feedback => await GetFeedbackContentAsync(reporterId, targetId, cancellationToken),
            TargetType.Answer => await GetAnswerContentAsync(reporterId, targetId, cancellationToken),
            TargetType.Application => await GetApplicationContentAsync(reporterId, targetId, cancellationToken),
            _ => Result.Failure<(string, string)>(ReportErrors.InvalidTargetType)
        };
    }

    private async Task<Result<(string content, string reportedId)>> GetJobContentAsync(string reporterId, int jobId, CancellationToken cancellationToken)
    {
        var job = await _context.Jobs
            .AsNoTracking()
            .Where(j => j.Id == jobId)
            .Select(j => new { j.JobTitle, j.Description, j.Experience, j.Address, j.EmployerId })
            .FirstOrDefaultAsync(cancellationToken);

        if (job is null)
            return Result.Failure<(string, string)>(ReportErrors.TargetNotFound);

        // Check if reporter is the owner of the job
        if (job.EmployerId == reporterId)
            return Result.Failure<(string, string)>(ReportErrors.CannotReportOwnContent);

        var content = $"عنوان الوظيفة: {job.JobTitle}";
        
        if (!string.IsNullOrWhiteSpace(job.Description))
            content += $"\nالوصف: {job.Description}";
        
        if (!string.IsNullOrWhiteSpace(job.Experience))
            content += $"\nالخبرة: {job.Experience}";
        
        if (!string.IsNullOrWhiteSpace(job.Address))
            content += $"\nالعنوان: {job.Address}";

        return Result.Success((content, job.EmployerId));
    }

    private async Task<Result<(string content, string reportedId)>> GetMessageContentAsync(string reporterId, int messageId, CancellationToken cancellationToken)
    {
        var message = await _context.Messages
            .AsNoTracking()
            .Where(m => m.Id == messageId)
            .Select(m => new { m.Content, m.SenderId })
            .FirstOrDefaultAsync(cancellationToken);

        if (message is null)
            return Result.Failure<(string, string)>(ReportErrors.TargetNotFound);

        // Check if reporter is the sender of the message
        if (message.SenderId == reporterId)
            return Result.Failure<(string, string)>(ReportErrors.CannotReportOwnContent);

        if (string.IsNullOrWhiteSpace(message.Content))
            return Result.Failure<(string, string)>(ReportErrors.EmptyContent);

        return Result.Success((message.Content, message.SenderId));
    }

    private async Task<Result<(string content, string reportedId)>> GetQuestionContentAsync(string reporterId, int questionId, CancellationToken cancellationToken)
    {
        var question = await _context.Questions
            .AsNoTracking()
            .Where(q => q.Id == questionId)
            .Select(q => new { q.QuestionText, q.WorkerId })
            .FirstOrDefaultAsync(cancellationToken);

        if (question is null)
            return Result.Failure<(string, string)>(ReportErrors.TargetNotFound);

        // Check if reporter is the owner of the question
        if (question.WorkerId == reporterId)
            return Result.Failure<(string, string)>(ReportErrors.CannotReportOwnContent);

        if (string.IsNullOrWhiteSpace(question.QuestionText))
            return Result.Failure<(string, string)>(ReportErrors.EmptyContent);

        return Result.Success((question.QuestionText, question.WorkerId));
    }

    private async Task<Result<(string content, string reportedId)>> GetFeedbackContentAsync(string reporterId, int feedbackId, CancellationToken cancellationToken)
    {
        var feedback = await _context.Feedbacks
            .AsNoTracking()
            .Where(f => f.Id == feedbackId)
            .Select(f => new { f.Message, f.FromUserId })
            .FirstOrDefaultAsync(cancellationToken);

        if (feedback is null)
            return Result.Failure<(string, string)>(ReportErrors.TargetNotFound);

        // Check if reporter is the sender of the feedback
        if (feedback.FromUserId == reporterId)
            return Result.Failure<(string, string)>(ReportErrors.CannotReportOwnContent);

        if (string.IsNullOrWhiteSpace(feedback.Message))
            return Result.Failure<(string, string)>(ReportErrors.EmptyContent);

        return Result.Success((feedback.Message, feedback.FromUserId));
    }

    private async Task<Result<(string content, string reportedId)>> GetAnswerContentAsync(string reporterId, int answerId, CancellationToken cancellationToken)
    {
        var answer = await _context.Answers
            .AsNoTracking()
            .Where(a => a.Id == answerId)
            .Select(a => new { a.AnswerText, a.EmployerId })
            .FirstOrDefaultAsync(cancellationToken);

        if (answer is null)
            return Result.Failure<(string, string)>(ReportErrors.TargetNotFound);

        // Check if reporter is the owner of the answer
        if (answer.EmployerId == reporterId)
            return Result.Failure<(string, string)>(ReportErrors.CannotReportOwnContent);

        if (string.IsNullOrWhiteSpace(answer.AnswerText))
            return Result.Failure<(string, string)>(ReportErrors.EmptyContent);

        return Result.Success((answer.AnswerText, answer.EmployerId));
    }

    private async Task<Result<(string content, string reportedId)>> GetApplicationContentAsync(string reporterId, int applicationId, CancellationToken cancellationToken)
    {
        var application = await _context.Applications
            .AsNoTracking()
            .Where(a => a.Id == applicationId)
            .Select(a => new { a.Message, a.WorkerId })
            .FirstOrDefaultAsync(cancellationToken);

        if (application is null)
            return Result.Failure<(string, string)>(ReportErrors.TargetNotFound);

        // Check if reporter is the owner of the application
        if (application.WorkerId == reporterId)
            return Result.Failure<(string, string)>(ReportErrors.CannotReportOwnContent);

        if (string.IsNullOrWhiteSpace(application.Message))
            return Result.Failure<(string, string)>(ReportErrors.EmptyContent);

        return Result.Success((application.Message, application.WorkerId));
    }

    public async Task<Result<ReportDetailsResponse>> GetReportByIdAsync(
        string userId, 
        int reportId, 
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "User {UserId} requesting report {ReportId}",
            userId, reportId
        );

        var report = await _context.Reports
            .AsNoTracking()
            .Where(r => r.Id == reportId)
            .Select(r => new ReportDetailsResponse(
                r.Id,
                r.ReporterId,
                r.ReportedId,
                r.ReportedContent,
                r.TargetType,
                r.Status,
                r.IsViolation,
                r.ViolationCategories,
                r.DetailedAnalysisInArabic,
                r.CreatedAt
            ))
            .FirstOrDefaultAsync(cancellationToken);

        if (report is null)
        {
            _logger.LogWarning("Report {ReportId} not found", reportId);
            return Result.Failure<ReportDetailsResponse>(ReportErrors.ReportNotFound);
        }

        // Validate that the user is either the reporter or the reported person
        if (report.ReporterId != userId && report.ReportedId != userId)
        {
            _logger.LogWarning(
                "User {UserId} is not authorized to view report {ReportId}",
                userId, reportId
            );
            return Result.Failure<ReportDetailsResponse>(ReportErrors.Unauthorized);
        }

        _logger.LogInformation(
            "Successfully returned report {ReportId} to user {UserId}",
            reportId, userId
        );

        return Result.Success(report);
    }
}
