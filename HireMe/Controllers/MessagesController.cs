using System.Security.Claims;
using HireMe.Contracts.Message.Requests;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HireMe.Controllers
{
    [Route("[controller]")]
    [ApiController]
    [Authorize]
    public class MessagesController : ControllerBase
    {
        private readonly IMessageService _messageService;

        public MessagesController(IMessageService messageService)
        {
            _messageService = messageService;
        }

        /// <summary>
        /// Send a message in a job connection
        /// </summary>
        /// <param name="request">Message details including job connection ID and content</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success status</returns>
        /// <remarks>
        /// **Validation Rules:**
        /// - Content: Required, max 2000 characters
        /// - JobConnectionId: Must be greater than 0
        /// 
        /// **Business Rules:**
        /// - User must be either the worker or employer of the job connection
        /// - Job connection must be in Active status
        /// - Must be within the interaction period (before InteractionEndDate)
        /// 
        /// Sample request:
        /// 
        ///     POST /Messages
        ///     {
        ///         "jobConnectionId": 5,
        ///         "content": "Hello, when can we start?"
        ///     }
        ///     
        /// </remarks>
        /// <response code="200">Message sent successfully</response>
        /// <response code="400">Bad request - Possible errors:
        /// - JobConnectionNotFound: The specified job connection does not exist
        /// - JobConnectionNotActive: The connection is not in Active status
        /// - UnauthorizedMessage: User is not part of this job connection
        /// - InteractionPeriodEnded: Cannot send message after interaction end date
        /// - EmptyMessageContent: Message content cannot be empty
        /// </response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> SendMessage(
            [FromBody] SendMessageRequest request,
            CancellationToken cancellationToken)
        {
            var senderId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var result = await _messageService.SendMessageAsync(senderId!, request, cancellationToken);

            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }
    }
}
