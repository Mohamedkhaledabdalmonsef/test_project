using System.Security.Claims;
using HireMe.Contracts.JobConnection.Requests;
using HireMe.Enums;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HireMe.Controllers
{
    [Route("[controller]")]
    [ApiController]
    [Authorize]
    public class JobConnectionsController : ControllerBase
    {
        private readonly IJobConnectionService _jobConnectionService;

        public JobConnectionsController(IJobConnectionService jobConnectionService)
        {
            _jobConnectionService = jobConnectionService;
        }

        /// <summary>
        /// Cancels an active job connection
        /// </summary>
        /// <remarks>
        /// This endpoint allows either the worker or employer to cancel an active job connection.
        /// The user type is determined from the authentication token.
        /// Only the worker or employer associated with the connection can cancel it.
        /// 
        /// Sample request:
        /// 
        ///     PUT /JobConnections/5/cancel
        ///     
        /// </remarks>
        /// <param name="jobConnectionId">The unique identifier of the job connection to cancel</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="204">Job connection cancelled successfully</response>
        /// <response code="400">Bad request - Possible errors:
        /// - JobConnectionNotFound: The specified job connection does not exist
        /// - JobConnectionNotActive: The connection is not in Active status
        /// - UnauthorizedCancellation: User is not the worker or employer of this connection
        /// </response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        [HttpPut("{jobConnectionId}/cancel")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> CancelJobConnection(
            [FromRoute] int jobConnectionId, 
            CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            
            var result = await _jobConnectionService.CancelJobConnectionAsync(userId!, jobConnectionId, userRoles, cancellationToken);

            return result.IsSuccess ? NoContent() : BadRequest(result.Error);
        }

        /// <summary>
        /// Retrieves all job connections that are still within the interaction window
        /// </summary>
        /// <remarks>
        /// This endpoint returns job connections where the InteractionEndDate has not yet passed,
        /// allowing users (workers or employers) to view active work relationships and take appropriate actions.
        /// 
        /// **Behavior:**
        /// - Returns connections where InteractionEndDate > current UTC time
        /// - Includes both Active and Cancelled connections if still within interaction window
        /// - Automatically scopes results based on authenticated user's role (Worker or Employer)
        /// - Returns the other party's information (employer for workers, worker for employers)
        /// 
        /// **Action Flags:**
        /// - `canChat`: true only if connection status is Active (both parties can chat)
        /// - `canFeedback`: true for all still-working connections (can leave feedback even if cancelled)
        /// - `canReport`: true for all still-working connections (can report issues even if cancelled)
        /// 
        /// This design provides optimal UX for mobile apps where users can navigate to chat, feedback,
        /// or report features directly from the connection list based on these flags.
        /// 
        /// Sample request:
        /// 
        ///     GET /JobConnections/still-working
        ///     
        /// Sample response:
        /// 
        ///     [
        ///         {
        ///             "id": 5,
        ///             "jobTitle": "Software Developer",
        ///             "startedAt": "2026-01-20T10:30:00Z",
        ///             "interactionEndDate": "2026-01-30T10:30:00Z",
        ///             "status": "Active",
        ///             "person": {
        ///                 "id": "employer-uuid-123",
        ///                 "fullName": "Ahmed Hassan",
        ///                 "imageUrl": "https://example.com/profiles/ahmed.jpg"
        ///             },
        ///             "canChat": true,
        ///             "canFeedback": true,
        ///             "canReport": true
        ///         },
        ///         {
        ///             "id": 3,
        ///             "jobTitle": "Delivery Driver",
        ///             "startedAt": "2026-01-15T08:00:00Z",
        ///             "interactionEndDate": "2026-01-29T08:00:00Z",
        ///             "status": "CancelledByEmployer",
        ///             "person": {
        ///                 "id": "worker-uuid-456",
        ///                 "fullName": "Mohamed Ali",
        ///                 "imageUrl": null
        ///             },
        ///             "canChat": false,
        ///             "canFeedback": true,
        ///             "canReport": true
        ///         }
        ///     ]
        ///     
        /// Response Fields:
        /// - id: Unique identifier of the job connection
        /// - jobTitle: Title of the job associated with this connection
        /// - startedAt: UTC timestamp when the connection was created
        /// - interactionEndDate: UTC timestamp when interaction window expires
        /// - status: Current status (Active, CancelledByWorker, CancelledByEmployer, Completed)
        /// - person: Information about the other party in the connection
        ///   * id: Unique identifier of the other user
        ///   * fullName: Full name of the other user
        ///   * imageUrl: Profile image URL (null if not set)
        /// - canChat: Whether chat feature is available (only true for Active connections)
        /// - canFeedback: Whether feedback can be submitted (true while still working)
        /// - canReport: Whether reports can be filed (true while still working)
        /// </remarks>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="200">Returns list of still-working job connections with action flags</response>
        /// <response code="400">Bad request - User role could not be determined</response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        [HttpGet("still-working")]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetStillWorkingConnections(CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();

            var result = await _jobConnectionService.GetStillWorkingConnectionsAsync(userId!, userRoles, cancellationToken);

            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }
    }
}
