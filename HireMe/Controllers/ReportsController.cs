using HireMe.Contracts.Report;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HireMe.Controllers;

/// <summary>
/// Manages user-submitted reports for inappropriate or problematic content
/// </summary>
/// <remarks>
/// This controller handles the reporting system that allows users to flag inappropriate content
/// across various parts of the application including jobs, messages, questions, answers, feedback, and applications.
/// 
/// **Key Features:**
/// - Submit reports for various content types (Jobs, Messages, Questions, Answers, Feedback, Applications)
/// - Specify report reasons (Harassment, Discrimination, Spam, Sexual Content, Violence, etc.)
/// - View personal report history and track report status
/// - Content snapshots preserved for moderation review
/// - Prevention of duplicate reports for the same content
/// 
/// **Authorization:**
/// All endpoints in this controller require authentication. Users must be logged in to submit or view reports.
/// 
/// **Background Processing:**
/// Reports are processed by background jobs for content moderation and automatic review.
/// See BackgroundJobs/ReportModerationBackgroundJob.cs for details.
/// </remarks>
[Route("[controller]")]
[ApiController]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    /// <summary>
    /// Create a report for inappropriate content
    /// </summary>
    /// <param name="request">Report details including target type, target ID, reason, and optional description</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Created report information</returns>
    /// <remarks>
    /// **Target Types:**
    /// - 0: Job
    /// - 1: ChatMessage
    /// - 2: Question
    /// - 3: Feedback
    /// - 4: Answer
    /// - 5: Application
    /// 
    /// 
    /// **Validations:**
    /// - Target must exist (Job, Message, Question, Feedback, Answer, or Application)
    /// - User cannot report their own content (ownership check)
    /// - Content must not be empty
    /// - Content must be at least 3 characters long (after trimming)
    /// - User cannot report the same content twice
    /// - A snapshot of the content is stored with the report
    /// 
    /// **Possible Errors:**
    /// - **Report.TargetNotFound**: The reported content does not exist
    /// - **Report.CannotReportOwnContent**: You cannot report your own content
    /// - **Report.EmptyContent**: Content is empty and cannot be reported
    /// - **Report.ContentTooShort**: Content is too short to be reported (minimum 3 characters)
    /// - **Report.DuplicateReport**: You have already reported this content
    /// - **Report.InvalidTargetType**: Invalid target type specified
    /// 
    /// Sample request:
    /// 
    ///     POST /Reports
    ///     {
    ///       "targetType": 1,
    ///       "targetId": 42
    ///     }
    /// 
    /// </remarks>
    /// <response code="200">Report created successfully</response>
    /// <response code="400">Invalid request or validation error</response>
    /// <response code="401">User is not authenticated</response>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateReport(
        [FromBody] CreateReportRequest request, 
        CancellationToken cancellationToken)
    {
        var reporterId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var result = await _reportService.CreateReportAsync(reporterId, request, cancellationToken);

        return result.IsSuccess 
            ? Ok() 
            : BadRequest(result.Error);
    }
}
