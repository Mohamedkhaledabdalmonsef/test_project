using System.Security.Claims;
using HireMe.Contracts.EmployerDashboard.Responses;
using HireMe.SeedingData;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HireMe.Controllers
{
    [Route("employer/dashboard")]
    [ApiController]
    [Authorize(Roles = DefaultRoles.Employer)]
    public class EmployerDashboardController : ControllerBase
    {
        private readonly IEmployerDashboardService _employerDashboardService;
        private readonly IJobService _jobService;

        public EmployerDashboardController(IEmployerDashboardService employerDashboardService, IJobService jobService)
        {
            _employerDashboardService = employerDashboardService;
            _jobService = jobService;
        }

        /// <summary>
        /// Get employer dashboard (PRIMARY ENTRY POINT FOR MOBILE APP)
        /// </summary>
        /// <remarks>
        /// Returns the main dashboard view for employer after login with published jobs:
        /// 
        /// Published Jobs - Shows all active job postings with:
        ///    - Job ID and title
        ///    - Pending applications count (applications with status = Applied, awaiting review)
        ///    - Unanswered questions count (questions without answers)
        ///    - Each card is clickable to view detailed analytics via GET /analytics/{jobId}
        ///    - Contains action buttons to view applications or questions for that job
        /// 
        /// This endpoint is designed as the home page entry point after login.
        /// 
        /// Sample response:
        /// 
        ///     {
        ///         "publishedJobs": [
        ///             {
        ///                 "id": 10,
        ///                 "jobTitle": "Senior Software Engineer",
        ///                 "pendingApplications": 12,
        ///                 "unansweredQuestions": 3
        ///             },
        ///             {
        ///                 "id": 9,
        ///                 "jobTitle": "Marketing Manager",
        ///                 "pendingApplications": 5,
        ///                 "unansweredQuestions": 0
        ///             }
        ///         ]
        ///     }
        /// </remarks>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="200">Dashboard data returned successfully.</response>
        /// <response code="401">User is not authenticated.</response>
        /// <response code="403">User is not authorized (not an employer).</response>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
        {
            var employerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var dashboard = await _employerDashboardService.GetEmployerDashboardAsync(employerId!, cancellationToken);
            return dashboard.IsSuccess ? Ok(dashboard.Value) : BadRequest(dashboard.Error);
        }


        /// <summary>
        /// Get analytics for a specific job
        /// </summary>
        /// <remarks>
        /// Returns comprehensive analytics for a specific job including:
        /// - Application statistics (total, applied, rejected, withdrawn, accepted at another job)
        /// - Number of unanswered questions
        /// - Job status: Published, InProgress, Completed, Closed, Cancelled
        /// 
        /// Only the employer who owns the job can access its analytics.
        /// 
        /// Sample response:
        /// 
        ///     {
        ///         "jobId": 5,
        ///         "jobStatus": "Published",
        ///         "numberOfApplications": 15,
        ///         "appliedApplications": 8,
        ///         "rejectedApplications": 4,
        ///         "withdrawnApplications": 2,
        ///         "acceptedAtAnotherJobApplications": 1,
        ///         "unansweredQuestions": 3,
        ///         "lastApplicationAt": "2026-01-20T10:00:00Z"
        ///     }
        /// </remarks>
        /// <param name="jobId">The job ID to get analytics for.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="200">Analytics returned successfully.</response>
        /// <response code="400">Invalid request or JobNotFound/JobNotOwnedByEmployer.</response>
        /// <response code="401">User is not authenticated.</response>
        /// <response code="403">User is not authorized (not an employer).</response>
        [HttpGet("analytics/{jobId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetJobAnalytics([FromRoute] int jobId, CancellationToken cancellationToken)
        {
            var employerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var analytics = await _employerDashboardService.GetJobAnalyticsAsync(employerId!, jobId, cancellationToken);
            return analytics.IsSuccess ? Ok(analytics.Value) : BadRequest(analytics.Error);
        }

        /// <summary>
        /// Get the recent 5 jobs for the employer
        /// </summary>
        /// <remarks>
        /// Returns summary information for the employer's 5 most recently created jobs including:
        /// - Job ID, title, governorate
        /// - Working days per week and hours per day
        /// - Number of questions and applications
        /// - Job status: Published, InProgress, Completed, Closed, Cancelled
        /// - CanUpdate: Indicates if the job can be updated (true when no applications with Applied status exist)
        /// 
        /// Sample response:
        /// 
        ///     [
        ///         {
        ///             "id": 10,
        ///             "jobTitle": "Senior Software Engineer",
        ///             "governorate": "Cairo",
        ///             "workingDaysPerWeek": 5,
        ///             "workingHoursPerDay": 8,
        ///             "numberOfQuestions": 3,
        ///             "numberOfApplications": 12,
        ///             "jobStatus": "Published",
        ///             "createdAt": "2026-01-20T10:00:00Z",
        ///             "canUpdate": false
        ///         },
        ///         {
        ///             "id": 9,
        ///             "jobTitle": "Marketing Manager",
        ///             "governorate": "Alexandria",
        ///             "workingDaysPerWeek": 6,
        ///             "workingHoursPerDay": 8,
        ///             "numberOfQuestions": 5,
        ///             "numberOfApplications": 8,
        ///             "jobStatus": "Closed",
        ///             "createdAt": "2026-01-15T10:00:00Z",
        ///             "canUpdate": true
        ///         }
        ///     ]
        /// </remarks>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="200">Recent jobs returned successfully.</response>
        /// <response code="401">User is not authenticated.</response>
        /// <response code="403">User is not authorized (not an employer).</response>
        [HttpGet("jobs/recent")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetRecentJobs(CancellationToken cancellationToken)
        {
            var employerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var recentJobs = await _employerDashboardService.GetRecentJobsAsync(employerId!, cancellationToken);
            return recentJobs.IsSuccess ? Ok(recentJobs.Value) : BadRequest(recentJobs.Error);
        }

        /// <summary>
        /// Get questions for a specific job with optional filter
        /// </summary>
        /// <remarks>
        /// Returns all questions asked by workers on a specific job with:
        /// 
        /// Worker Information:
        ///    - Worker ID, name, and profile image URL
        /// 
        /// Question Details:
        ///    - Question ID, text, created date, and update status
        /// 
        /// Answer Details (if exists):
        ///    - Answer ID, text, created date, and update status
        /// 
        /// Query Parameter (hasAnswer):
        ///    - null: Returns all questions (answered and unanswered)
        ///    - true: Returns only answered questions
        ///    - false: Returns only unanswered questions
        /// 
        /// Sample response:
        /// 
        ///     {
        ///         "totalQuestions": 15,
        ///         "items": [
        ///             {
        ///                 "worker": {
        ///                     "id": "user123",
        ///                     "name": "Ahmed Ali",
        ///                     "imageUrl": "https://example.com/profiles/ahmed.jpg"
        ///                 },
        ///                 "question": {
        ///                     "id": 45,
        ///                     "title": "What is the working schedule?",
        ///                     "createdAt": "2026-02-04T14:30:00Z",
        ///                     "isUpdated": false
        ///                 },
        ///                 "answer": {
        ///                     "id": 12,
        ///                     "text": "The working schedule is from 9 AM to 5 PM",
        ///                     "createdAt": "2026-02-04T15:00:00Z",
        ///                     "isUpdated": false
        ///                 }
        ///             }
        ///         ]
        ///     }
        /// </remarks>
        /// <param name="jobId">The job ID to get questions for.</param>
        /// <param name="hasAnswer">Optional filter: true for answered, false for unanswered, null for all questions.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="200">Questions returned successfully.</response>
        /// <response code="400">Job not found or does not belong to employer.</response>
        /// <response code="401">User is not authenticated.</response>
        /// <response code="403">User is not authorized (not an employer).</response>
        [HttpGet("jobs/{jobId}/questions")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetQuestions([FromRoute] int jobId, [FromQuery] bool? hasAnswer, CancellationToken cancellationToken = default)
        {
            var employerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _employerDashboardService.GetEmployerQuestionsAsync(employerId!, jobId, hasAnswer, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Get all applications for a specific job with worker information
        /// </summary>
        /// <remarks>
        /// Returns a list of all applications for a specific job with detailed worker information.
        /// Applications can be optionally filtered by status.
        /// 
        /// Application Information:
        ///    - Application ID
        ///    - Message from worker (optional)
        ///    - Current status (Applied, Accepted, Rejected, Withdrawn, etc.)
        ///    - Created date, last updated date, and status change date
        /// 
        /// Worker Information:
        ///    - Worker ID and full name
        ///    - Profile image URL
        ///    - Average rating (0-5) and total ratings count
        ///    - Phone number for contact
        /// 
        /// Application Status Values:
        ///    - Applied (0): Initial application submitted
        ///    - Accepted (1): Employer accepted the application
        ///    - Rejected (2): Employer rejected the application
        ///    - Withdrawn (3): Worker withdrew the application
        ///    - WorkerAcceptedAtAnotherJob (4): Worker accepted another job offer
        ///    - EmployerChooseAnotherWorker (5): Employer chose a different worker
        ///    - JobClosed (6): Job was closed before decision
        /// 
        /// Query Parameters:
        ///    - None (returns all applications for the job)
        /// 
        /// Sample response:
        /// 
        ///     [
        ///         {
        ///             "applicationId": 42,
        ///             "message": "I am very interested in this position and have 5 years of experience.",
        ///             "status": 0,
        ///             "createdAt": "2026-02-10T09:30:00Z",
        ///             "updatedAt": null,
        ///             "statusChangedAt": null,
        ///             "worker": {
        ///                 "workerId": "user789",
        ///                 "fullName": "Ahmed Mohamed Ali",
        ///                 "imageUrl": "https://example.com/profiles/ahmed.jpg",
        ///                 "averageRating": 4.5,
        ///                 "totalRatingsCount": 12,
        ///                 "phoneNumber": "+201234567890"
        ///             }
        ///         },
        ///         {
        ///             "applicationId": 38,
        ///             "message": "Looking forward to working with you.",
        ///             "status": 0,
        ///             "createdAt": "2026-02-09T14:20:00Z",
        ///             "updatedAt": null,
        ///             "statusChangedAt": null,
        ///             "worker": {
        ///                 "workerId": "user456",
        ///                 "fullName": "Fatima Hassan",
        ///                 "imageUrl": null,
        ///                 "averageRating": 4.8,
        ///                 "totalRatingsCount": 25,
        ///                 "phoneNumber": "+201098765432"
        ///             }
        ///         }
        ///     ]
        /// </remarks>
        /// <param name="jobId">The job ID to get applications for.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="200">Applications returned successfully.</response>
        /// <response code="400">Job not found or employer does not own the job.</response>
        /// <response code="401">User is not authenticated.</response>
        /// <response code="403">User is not authorized (not an employer).</response>
        [HttpGet("jobs/{jobId}/applications")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetApplicationsForReview([FromRoute] int jobId, CancellationToken cancellationToken)
        {
            var employerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _employerDashboardService.GetApplicationsForEmployerReviewAsync(employerId!, jobId, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }
    }
}
