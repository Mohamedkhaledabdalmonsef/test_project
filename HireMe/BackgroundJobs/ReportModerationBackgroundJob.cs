using HireMe.Enums;
using HireMe.Persistence;
using HireMe.Services;
using Microsoft.EntityFrameworkCore;

namespace HireMe.BackgroundJobs;

public interface IReportModerationBackgroundJob
{
    Task ProcessReportAsync(int reportId, CancellationToken cancellationToken = default);
}

public class ReportModerationBackgroundJob : IReportModerationBackgroundJob
{
    private readonly AppDbContext _context;
    private readonly ILogger<ReportModerationBackgroundJob> _logger;
    private readonly IModerationService _moderationService;
    private readonly INotificationService _notificationService;
    private const double AUTO_RESOLUTION_CONFIDENCE_THRESHOLD = 0.7;

    public ReportModerationBackgroundJob(
        AppDbContext context,
        ILogger<ReportModerationBackgroundJob> logger,
        IModerationService moderationService,
        INotificationService notificationService)
    {
        _context = context;
        _logger = logger;
        _moderationService = moderationService;
        _notificationService = notificationService;
    }

    public async Task ProcessReportAsync(int reportId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting report moderation for report {ReportId}", reportId);

            // Fetch the report
            var report = await _context.Reports
                .Include(r => r.Reporter)
                .FirstOrDefaultAsync(r => r.Id == reportId && r.Status == ReportStatus.Pending, cancellationToken);

            if (report == null)
            {
                _logger.LogWarning("Report {ReportId} not found or not pending", reportId);
                return;
            }

            _logger.LogInformation("Processing report {ReportId} for {TargetType} ID {TargetId}",
                report.Id, report.TargetType, report.TargetId);

            // Call moderation service for content moderation (using Gemini by default)
            var moderationResult = await _moderationService.ModerateContentAsync(
                report.ReportedContent,
                LlmProvider.Grok,
                cancellationToken);

            // Store LLM analysis results
            report.IsViolation = !moderationResult.IsApproved;
            report.ConfidenceScore = moderationResult.ConfidenceScore ?? 0.5;
            report.ViolationCategories = moderationResult.Categories != null 
                ? string.Join(", ", moderationResult.Categories) 
                : null;
            report.DetailedAnalysisInArabic = moderationResult.DetailedAnalysis;
            report.ReviewedAt = DateTime.UtcNow;
            report.UpdatedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "Report {ReportId} analysis complete. IsViolation: {IsViolation}, Confidence: {Confidence}",
                report.Id, report.IsViolation, report.ConfidenceScore);

            // Auto-resolve if confidence is high enough
            if (report.ConfidenceScore >= AUTO_RESOLUTION_CONFIDENCE_THRESHOLD)
            {
                if (report.IsViolation == true)
                {
                    // Violation detected with high confidence
                    report.Status = ReportStatus.Resolved;
                    _logger.LogInformation(
                        "Report {ReportId} auto-resolved as violation with confidence {Confidence}",
                        report.Id, report.ConfidenceScore);

                    // Hide the flagged content
                    await HideFlaggedContentAsync(report.TargetType, report.TargetId, cancellationToken);

                    // Notify reporter that their report was resolved
                    await NotifyReporterAsync(report, moderationResult.Reason, cancellationToken);

                    // Notify the reported user about content violation
                    await NotifyReportedUserAsync(report, moderationResult.Reason, cancellationToken);
                }
                else
                {
                    // No violation detected with high confidence
                    report.Status = ReportStatus.Rejected;
                    _logger.LogInformation(
                        "Report {ReportId} auto-rejected (no violation) with confidence {Confidence}",
                        report.Id, report.ConfidenceScore);

                    // Notify reporter that their report was reviewed
                    await NotifyReporterAsync(report, "تم مراجعة بلاغك. لم يتم العثور على مخالفة للسياسات.", cancellationToken);
                }
            }
            else
            {
                // Low confidence - requires manual review
                report.Status = ReportStatus.UnderReview;
                _logger.LogInformation(
                    "Report {ReportId} moved to manual review due to low confidence {Confidence}",
                    report.Id, report.ConfidenceScore);

                // notify reporter that their report is under review
                await NotifyReporterAsync(report, "تم مراجعة بلاغك. يحتاج إلى مراجعة يدوية بسبب عدم وضوح القرار.", cancellationToken);
            }

            // Save changes
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Report {ReportId} moderation completed successfully", reportId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Critical error in report moderation background job");
            throw;
        }
    }

    private async Task HideFlaggedContentAsync(TargetType targetType, int targetId, CancellationToken cancellationToken)
    {
        try
        {
            switch (targetType)
            {
                case TargetType.Job:
                    var job = await _context.Jobs.FindAsync(new object[] { targetId }, cancellationToken);
                    if (job != null)
                    {
                        job.IsDeleted = true;
                        job.UpdatedAt = DateTime.UtcNow;
                        _logger.LogInformation("Job {JobId} hidden due to policy violation", targetId);
                    }
                    break;

                case TargetType.ChatMessage:
                    var message = await _context.Messages.FindAsync(new object[] { targetId }, cancellationToken);
                    if (message != null)
                    {
                        message.IsDeleted = true;
                        message.UpdatedAt = DateTime.UtcNow;
                        _logger.LogInformation("Message {MessageId} hidden due to policy violation", targetId);
                    }
                    break;

                case TargetType.Question:
                    var question = await _context.Questions.FindAsync(new object[] { targetId }, cancellationToken);
                    if (question != null)
                    {
                        question.IsDeleted = true;
                        question.UpdatedAt = DateTime.UtcNow;
                        _logger.LogInformation("Question {QuestionId} hidden due to policy violation", targetId);
                    }
                    break;

                case TargetType.Answer:
                    var answer = await _context.Answers.FindAsync(new object[] { targetId }, cancellationToken);
                    if (answer != null)
                    {
                        answer.IsDeleted = true;
                        answer.UpdatedAt = DateTime.UtcNow;
                        _logger.LogInformation("Answer {AnswerId} hidden due to policy violation", targetId);
                    }
                    break;

                case TargetType.Feedback:
                    var feedback = await _context.Feedbacks.FindAsync(new object[] { targetId }, cancellationToken);
                    if (feedback != null)
                    {
                        // Only clear the message content, keep the feedback entity and rating
                        feedback.Message = null;
                        feedback.UpdatedAt = DateTime.UtcNow;
                        _logger.LogInformation("Feedback {FeedbackId} message content cleared due to policy violation", targetId);
                    }
                    break;

                case TargetType.Application:
                    var application = await _context.Applications.FindAsync(new object[] { targetId }, cancellationToken);
                    if (application != null)
                    {
                        application.IsDeleted = true;
                        application.UpdatedAt = DateTime.UtcNow;
                        _logger.LogInformation("Application {ApplicationId} hidden due to policy violation", targetId);
                    }
                    break;

                default:
                    _logger.LogWarning("Unknown target type {TargetType} for content hiding", targetType);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error hiding {TargetType} with ID {TargetId}", targetType, targetId);
        }
    }

    private async Task NotifyReporterAsync(Models.Report report, string? reason, CancellationToken cancellationToken)
    {
        try
        {
            var title = report.Status == ReportStatus.Resolved
                ? "تم حل البلاغ"
                : "تم مراجعة البلاغ";

            var body = report.Status == ReportStatus.Resolved
                ? $"تم مراجعة بلاغك وتم اتخاذ الإجراء المناسب. {reason ?? ""}"
                : $"تم مراجعة بلاغك. {reason ?? ""}";

            await _notificationService.SendNotificationAsync(
                report.ReporterId,
                NotificationType.ReportResolved,
                title,
                body,
                report.Id,
                new Dictionary<string, string>
                {
                    { "reportId", report.Id.ToString() },
                    { "status", report.Status.ToString() }
                });

            _logger.LogInformation("Sent resolution notification to reporter {ReporterId} for report {ReportId}",
                report.ReporterId, report.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending notification to reporter {ReporterId}", report.ReporterId);
        }
    }

    private async Task NotifyReportedUserAsync(Models.Report report, string? reason, CancellationToken cancellationToken)
    {
        try
        {

            var title = "تنبيه بشأن المحتوى";
            var body = $"تم الإبلاغ عن محتوى خاص بك ووجد أنه ينتهك سياسات المنصة. {reason ?? ""}";

            await _notificationService.SendNotificationAsync(
                report.ReportedId,
                NotificationType.ContentViolationDetected,
                title,
                body,
                report.Id,
                new Dictionary<string, string>
                {
                    { "reportId", report.Id.ToString() },
                    { "targetType", report.TargetType.ToString() },
                    { "targetId", report.TargetId.ToString() }
                });

            _logger.LogInformation(
                "Sent violation notification to reported user {UserId} for {TargetType} ID {TargetId}",
                report.ReportedId, report.TargetType, report.TargetId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error sending notification to reported user for {TargetType} ID {TargetId}",
                report.TargetType, report.TargetId);
        }
    }
}
