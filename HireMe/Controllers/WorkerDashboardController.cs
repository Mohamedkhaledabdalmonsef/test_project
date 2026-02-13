using System.Security.Claims;
using HireMe.SeedingData;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HireMe.Controllers;

[Route("worker/dashboard")]
[ApiController]
[Authorize(Roles = DefaultRoles.Worker)]
public class WorkerDashboardController : ControllerBase
{
    private readonly IWorkerDashboardService _workerDashboardService;

    public WorkerDashboardController(IWorkerDashboardService workerDashboardService)
    {
        _workerDashboardService = workerDashboardService;
    }

    /// <summary>
    /// Get worker dashboard (PRIMARY ENTRY POINT FOR WORKER MOBILE APP)
    /// </summary>
    /// <remarks>
    /// Returns context-aware dashboard data based on worker's job connection status with optimized performance:
    /// 
    /// **Two Dashboard Modes**:
    /// 
    /// **MODE 1: Active Job Connection** (Status = "Active" AND InteractionEndDate not passed)
    /// - Worker is currently employed and CANNOT apply to other jobs
    /// - Available actions: Chat with employer, give feedback, make reports
    /// - Returns: Only activeConnection details (applications and questions are null)
    /// - Performance: Single database query
    /// 
    /// **MODE 2: Available for Work** (No connection OR Status = "CancelledByEmployer" OR "CancelledByWorker")
    /// - Worker is available and CAN apply to jobs
    /// - Available actions: Apply to jobs, ask questions, give feedback, make reports
    /// - Chat: Closed if connection was cancelled
    /// - Returns: Full application and question analytics
    /// - ActiveConnection: Can be present with cancelled status (not null) OR null if never had connection
    /// - Performance: 3 parallel database queries
    /// 
    /// **Application Analytics (MODE 2 only)**:
    /// - Filtered by latest JobConnection date if exists (excludes historical data from previous jobs)
    /// - Statistics calculated at database level using aggregation
    /// - Total: Total applications in current job search cycle
    /// - Pending: Awaiting employer response (status = Applied)
    /// - Rejected: Rejected by employer (status = Rejected)
    /// - Closed: Job was closed by employer (status = JobClosed)
    /// - ChooseAnotherPerson: Employer selected another candidate (status = EmployerChooseAnotherWorker)
    /// - Withdrawn: Cancelled by worker (status = Withdrawn)
    /// 
    /// **Question Analytics (MODE 2 only)**:
    /// - Filtered by latest JobConnection date if exists
    /// - Single query with conditional aggregation for performance
    /// - AnsweredQuestions: Employer responded, job still Published
    /// - UnansweredQuestions: Awaiting employer response, job still Published
    /// 
    /// **Active Connection Details**:
    /// - Returned if any job connection exists (active or cancelled)
    /// - Includes: Job title, employer info, contract end date, days remaining, status
    /// - Status values: "Active", "CancelledByEmployer", "CancelledByWorker"
    /// - Mode determined by status field
    /// 
    /// **Sample Response - MODE 1 (Currently Employed)**:
    /// 
    ///     {
    ///         "applications": null,
    ///         "questions": null,
    ///         "activeConnection": {
    ///             "jobConnectionId": 5,
    ///             "jobTitle": "Senior Software Engineer",
    ///             "personName": "Ahmed Mohamed",
    ///             "personImageProfile": "profile.jpg",
    ///             "contractEndDate": "2026-02-15T10:00:00Z",
    ///             "daysRemaining": 24,
    ///             "status": "Active"
    ///         }
    ///     }
    /// 
    /// **Sample Response - MODE 2 (Available, with cancelled connection)**:
    /// 
    ///     {
    ///         "applications": {
    ///             "total": 8,
    ///             "pending": 5,
    ///             "rejected": 2,
    ///             "closed": 1,
    ///             "chooseAnotherPerson": 0,
    ///             "withdrawn": 1
    ///         },
    ///         "questions": {
    ///             "answeredQuestions": 3,
    ///             "unansweredQuestions": 2
    ///         },
    ///         "activeConnection": {
    ///             "jobConnectionId": 5,
    ///             "jobTitle": "Senior Software Engineer",
    ///             "personName": "Ahmed Mohamed",
    ///             "personImageProfile": "profile.jpg",
    ///             "contractEndDate": "2026-02-15T10:00:00Z",
    ///             "daysRemaining": -5,
    ///             "status": "CancelledByEmployer"
    ///         }
    ///     }
    /// 
    /// **Sample Response - MODE 2 (Available, never had connection)**:
    /// 
    ///     {
    ///         "applications": {
    ///             "total": 8,
    ///             "pending": 5,
    ///             "rejected": 2,
    ///             "closed": 1,
    ///             "chooseAnotherPerson": 0,
    ///             "withdrawn": 1
    ///         },
    ///         "questions": {
    ///             "answeredQuestions": 3,
    ///             "unansweredQuestions": 2
    ///         },
    ///         "activeConnection": null
    ///     }
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Dashboard data returned successfully.</response>
    /// <response code="401">User is not authenticated.</response>
    /// <response code="403">User is not authorized (not a worker).</response>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
    {
        var workerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var dashboard = await _workerDashboardService.GetWorkerDashboardAsync(workerId!, cancellationToken);
        return dashboard.IsSuccess ? Ok(dashboard.Value) : BadRequest(dashboard.Error);
    }

    /// <summary>
    /// Get worker's questions with job and answer details
    /// </summary>
    /// <remarks>
    /// Returns questions asked by the worker filtered by answer status and job connection history.
    /// 
    /// **Filtering Logic**:
    /// - Questions are filtered to only show those created AFTER the latest JobConnection.CreatedAt (if exists)
    /// - This separates current job search questions from historical employment data
    /// - Optional hasAnswer parameter filters by answer status
    /// 
    /// **Response Structure**:
    /// - totalQuestions: Total count of questions matching filters
    /// - hasAnswer: Whether at least one question has been answered
    /// - items: List of questions with job, question, and answer details
    /// 
    /// **Query Parameters**:
    /// - hasAnswer (optional): Filter questions by answer status
    ///   - true: Only return answered questions
    ///   - false: Only return unanswered questions
    ///   - null/omitted: Return all questions
    /// 
    /// **Question Status**:
    /// - If Answer is null: Question is unanswered
    /// - If Answer exists: Question has been answered by employer
    /// - IsUpdated flag indicates if question/answer was edited after creation
    /// 
    /// **Sample Response**:
    /// 
    ///     {
    ///         "totalQuestions": 5,
    ///         "hasAnswer": true,
    ///         "items": [
    ///             {
    ///                 "job": {
    ///                     "id": 10,
    ///                     "title": "Software Engineer",
    ///                     "salary": 5000.00,
    ///                     "createdAt": "2026-01-15T10:00:00Z",
    ///                     "isUpdated": false
    ///                 },
    ///                 "question": {
    ///                     "id": 25,
    ///                     "title": "What are the working hours?",
    ///                     "createdAt": "2026-01-20T14:30:00Z",
    ///                     "isUpdated": false
    ///                 },
    ///                 "answer": {
    ///                     "id": 12,
    ///                     "text": "Working hours are 9 AM to 5 PM",
    ///                     "createdAt": "2026-01-21T09:00:00Z",
    ///                     "isUpdated": false
    ///                 }
    ///             }
    ///         ]
    ///     }
    /// </remarks>
    /// <param name="hasAnswer">Optional filter: true for answered questions, false for unanswered, null for all.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Questions retrieved successfully.</response>
    /// <response code="401">User is not authenticated.</response>
    /// <response code="403">User is not authorized (not a worker).</response>
    [HttpGet("questions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetQuestions([FromQuery] bool? hasAnswer, CancellationToken cancellationToken = default)
    {
        var workerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _workerDashboardService.GetWorkerQuestionsAsync(workerId!, hasAnswer, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    /// <summary>
    /// Get worker's applications with job and employer details
    /// </summary>
    /// <remarks>
    /// Returns all applications submitted by the worker with comprehensive job and employer information.
    /// Applications are filtered to only show those created AFTER the latest JobConnection.CreatedAt.
    /// 
    /// **Filtering Logic**:
    /// - Applications are filtered to only show those created AFTER the most recent job connection
    /// - This separates current job search applications from historical employment data
    /// - If worker never had a job connection, all applications are returned
    /// 
    /// **Response Structure**:
    /// - List of applications ordered by creation date (newest first)
    /// - Each application includes:
    ///   * Application details (ID, message, status, timestamps)
    ///   * Basic job information (ID, title, salary, location, hours, days)
    /// 
    /// **Application Status Values**:
    /// - Applied (0): Initial application submitted, awaiting employer response
    /// - Accepted (1): Employer accepted the application
    /// - Rejected (2): Employer rejected the application
    /// - Withdrawn (3): Worker withdrew the application
    /// - WorkerAcceptedAtAnotherJob (4): Worker accepted another job offer
    /// - EmployerChooseAnotherWorker (5): Employer chose a different candidate
    /// - JobClosed (6): Job was closed before decision
    /// 
    /// **Sample Response**:
    /// 
    ///     [
    ///         {
    ///             "applicationId": 42,
    ///             "message": "I am very interested in this position.",
    ///             "status": 0,
    ///             "createdAt": "2026-02-10T09:30:00Z",
    ///             "updatedAt": null,
    ///             "statusChangedAt": null,
    ///             "job": {
    ///                 "jobId": 15,
    ///                 "jobTitle": "Software Engineer",
    ///                 "salary": 5000.00,
    ///                 "governorateName": "Cairo",
    ///                 "workingHoursPerDay": 8,
    ///                 "workingDaysPerWeek": 5
    ///             }
    ///         }
    ///     ]
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Applications retrieved successfully.</response>
    /// <response code="401">User is not authenticated.</response>
    /// <response code="403">User is not authorized (not a worker).</response>
    [HttpGet("applications")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetApplications(CancellationToken cancellationToken)
    {
        var workerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _workerDashboardService.GetApplicationsForWorkerReviewAsync(workerId!, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }
}
