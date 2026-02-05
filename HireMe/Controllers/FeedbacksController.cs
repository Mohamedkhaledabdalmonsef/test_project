using HireMe.Contracts.Feedback;
using HireMe.Contracts.Feedback.Requests;
using HireMe.Contracts.Feedback.Responses;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HireMe.Controllers
{
    [Route("[controller]")]
    [ApiController]
    [Authorize]
    public class FeedbacksController : ControllerBase
    {
        private readonly IFeedbackService _feedbackService;

        public FeedbacksController(IFeedbackService feedbackService)
        {
            _feedbackService = feedbackService;
        }

        /// <summary>
        /// Add feedback for a job connection
        /// </summary>
        /// <param name="request">Feedback details including job connection ID, rating (1-5), and optional message</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success or error result</returns>
        /// <remarks>
        /// **Validation Rules:**
        /// - Rating: Must be between 1 and 5 (inclusive)
        /// - Message: Cannot exceed 500 characters (optional)
        /// 
        /// **Possible Errors:**
        /// - **Feedback.JobConnectionNotFound** (Code: Feedback.JobConnectionNotFound): Job connection not found.
        /// - **Feedback.InteractionPeriodEnded** (Code: Feedback.InteractionPeriodEnded): Cannot submit feedback after the interaction end date.
        /// - **Feedback.NotPartOfConnection** (Code: Feedback.NotPartOfConnection): You are not part of this job connection.
        /// - **Feedback.AlreadyExists** (Code: Feedback.AlreadyExists): You have already submitted feedback for this job connection.
        /// </remarks>
        /// <response code="200">Feedback created successfully</response>
        /// <response code="400">Invalid request or business rule violation</response>
        /// <response code="401">User is not authenticated</response>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> AddFeedback([FromBody] AddFeedbackRequest request, CancellationToken cancellationToken)
        {
            var fromUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var result = await _feedbackService.AddFeedbackAsync(fromUserId, request, cancellationToken);

            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }

        /// <summary>
        /// Get my feedback for a specific job connection
        /// </summary>
        /// <param name="jobConnectionId">The job connection ID</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Feedback details if found</returns>
        /// <remarks>
        /// **Possible Errors:**
        /// - **Feedback.JobConnectionNotFound** (Code: Feedback.JobConnectionNotFound): Job connection not found.
        /// - **Feedback.NotPartOfConnection** (Code: Feedback.NotPartOfConnection): You are not part of this job connection.
        /// - **Feedback.NotFound** (Code: Feedback.NotFound): Feedback not found for this job connection.
        /// </remarks>
        /// <response code="200">Returns the feedback details</response>
        /// <response code="400">Invalid request or business rule violation</response>
        /// <response code="401">User is not authenticated</response>
        [HttpGet("me/feedbacks")]
        [ProducesResponseType(typeof(FeedbackResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetMyFeedback([FromQuery] int jobConnectionId, CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var result = await _feedbackService.GetMyFeedbackAsync(userId, jobConnectionId, cancellationToken);

            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Update my feedback for a specific job connection
        /// </summary>
        /// <param name="request">Updated feedback details including job connection ID, rating (1-5), and optional message</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success or error result</returns>
        /// <remarks>
        /// **Validation Rules:**
        /// - Rating: Must be between 1 and 5 (inclusive)
        /// - Message: Cannot exceed 500 characters (optional)
        /// - Can only update feedback that is not yet visible (IsVisible = false)
        /// - Can only update before the interaction end date
        /// 
        /// **Possible Errors:**
        /// - **Feedback.NotFound** (Code: Feedback.NotFound): Feedback not found for this job connection.
        /// - **Feedback.AlreadyVisible** (Code: Feedback.AlreadyVisible): Cannot modify feedback that is already visible.
        /// - **Feedback.InteractionPeriodEnded** (Code: Feedback.InteractionPeriodEnded): Cannot update feedback after the interaction end date.
        /// </remarks>
        /// <response code="200">Feedback updated successfully</response>
        /// <response code="400">Invalid request or business rule violation</response>
        /// <response code="401">User is not authenticated</response>
        [HttpPut("me/feedbacks")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> UpdateMyFeedback([FromBody] UpdateFeedbackRequest request, CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var result = await _feedbackService.UpdateFeedbackAsync(userId, request, cancellationToken);

            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }

        /// <summary>
        /// Delete my feedback for a specific job connection
        /// </summary>
        /// <param name="jobConnectionId">The job connection ID</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success or error result</returns>
        /// <remarks>
        /// **Validation Rules:**
        /// - Can only delete feedback that is not yet visible (IsVisible = false)
        /// - Can only delete before the interaction end date
        /// 
        /// **Possible Errors:**
        /// - **Feedback.NotFound** (Code: Feedback.NotFound): Feedback not found for this job connection.
        /// - **Feedback.AlreadyVisible** (Code: Feedback.AlreadyVisible): Cannot delete feedback that is already visible.
        /// - **Feedback.InteractionPeriodEnded** (Code: Feedback.InteractionPeriodEnded): Cannot delete feedback after the interaction end date.
        /// </remarks>
        /// <response code="200">Feedback deleted successfully</response>
        /// <response code="400">Invalid request or business rule violation</response>
        /// <response code="401">User is not authenticated</response>
        [HttpDelete("me/feedbacks")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> DeleteMyFeedback([FromQuery] int jobConnectionId, CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var result = await _feedbackService.DeleteFeedbackAsync(userId, jobConnectionId, cancellationToken);

            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }

        /// <summary>
        /// Get all received feedbacks
        /// </summary>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of received feedbacks with sender information</returns>
        /// <remarks>
        /// Returns all visible feedbacks that the current user has received from others.
        /// Feedbacks are ordered by creation date (newest first) and only include visible feedbacks (IsVisible = true).
        /// 
        /// **Response Structure:**
        /// 
        /// Each feedback object contains:
        /// - **Id** (int): Unique identifier of the feedback
        /// - **JobConnectionId** (int): The job connection this feedback is related to
        /// - **Rating** (int): Rating value from 1 to 5 stars
        /// - **Message** (string?): Optional feedback message/comment
        /// - **CreatedAt** (DateTime): When the feedback was created
        /// - **FromUser** (object): Information about the person who gave the feedback
        ///   - **Id** (string): User ID of the feedback sender
        ///   - **Name** (string): Full name of the feedback sender (FirstName + LastName)
        ///   - **ImageUrl** (string?): Profile image URL of the feedback sender
        /// 
        /// **Example Response:**
        /// ```json
        /// [
        ///   {
        ///     "id": 1,
        ///     "jobConnectionId": 5,
        ///     "rating": 5,
        ///     "message": "Great professional to work with!",
        ///     "createdAt": "2026-02-05T10:30:00Z",
        ///     "fromUser": {
        ///       "id": "user123",
        ///       "name": "John Doe",
        ///       "imageUrl": "https://example.com/profiles/john.jpg"
        ///     }
        ///   }
        /// ]
        /// ```
        /// </remarks>
        /// <response code="200">Returns the list of received feedbacks with sender details</response>
        /// <response code="401">User is not authenticated</response>
        [HttpGet("me/feedbacks/received")]
        [ProducesResponseType(typeof(List<ReceivedFeedbackResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetReceivedFeedbacks(CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var result = await _feedbackService.GetReceivedFeedbacksAsync(userId, cancellationToken);

            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }
    }
}
