using System.Security.Claims;
using HireMe.Contracts.Message.Requests;
using HireMe.Contracts.Message.Responses;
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
        /// <response code="200">Message sent successfully with message details and IsMine flag set to true</response>
        /// <response code="400">Bad request - Possible errors:
        /// - JobConnectionNotFound: The specified job connection does not exist
        /// - JobConnectionNotActive: The connection is not in Active status
        /// - UnauthorizedMessage: User is not part of this job connection
        /// - InteractionPeriodEnded: Cannot send message after interaction end date
        /// - EmptyMessageContent: Message content cannot be empty
        /// </response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        [HttpPost]
        [ProducesResponseType(typeof(ChatMessageResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> SendMessage(
            [FromBody] SendMessageRequest request,
            CancellationToken cancellationToken)
        {
            var senderId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var result = await _messageService.SendMessageAsync(senderId!, request, cancellationToken);

            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Get chat messages for a job connection
        /// </summary>
        /// <param name="jobConnectionId">The job connection ID to load chat for (must be a positive integer)</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Chat conversation with other participant details, last 20 messages, and chat availability status</returns>
        /// <remarks>
        /// **Retrieves the chat conversation for a job connection with:**
        /// - Other participant information (ID, full name, profile image URL)
        /// - Last 20 messages ordered chronologically by sent time (oldest to newest)
        /// - IsMine boolean flag on each message for easy sender identification (true if authenticated user sent it)
        /// - Message read status and timestamps
        /// - CanChat flag indicating if users can still send messages (connection is active and within interaction period)
        /// 
        /// **Validation Rules:**
        /// - jobConnectionId: Must be a positive integer
        /// 
        /// **Business Rules:**
        /// - User must be authenticated
        /// - User must be either the worker or employer of the specified job connection
        /// - Job connection must exist in the system
        /// 
        /// **Use Cases:**
        /// - Display chat history in mobile/web applications
        /// - Load conversation when user taps on a job connection
        /// - Show message history with visual distinction between sent and received messages
        /// 
        /// Sample request:
        /// 
        ///     GET /Messages/5
        /// 
        /// Sample response:
        /// 
        ///     {
        ///         "jobConnectionId": 5,
        ///         "otherParticipant": {
        ///             "id": "employer-uuid-123",
        ///             "name": "Ahmed Hassan",
        ///             "imageUrl": "https://example.com/profiles/ahmed.jpg"
        ///         },
        ///         "messages": [
        ///             {
        ///                 "id": 101,
        ///                 "content": "Hello, I'm interested in this position",
        ///                 "sentAt": "2026-02-01T10:30:00Z",
        ///                 "isRead": true,
        ///                 "readAt": "2026-02-01T10:35:00Z",
        ///                 "isMine": true
        ///             },
        ///             {
        ///                 "id": 102,
        ///                 "content": "Great! When can you start?",
        ///                 "sentAt": "2026-02-01T10:40:00Z",
        ///                 "isRead": true,
        ///                 "readAt": "2026-02-01T10:45:00Z",
        ///                 "isMine": false
        ///             },
        ///             {
        ///                 "id": 103,
        ///                 "content": "I can start next week",
        ///                 "sentAt": "2026-02-01T11:00:00Z",
        ///                 "isRead": false,
        ///                 "readAt": null,
        ///                 "isMine": true
        ///             }
        ///         ],
        ///         "canChat": true
        ///     }
        /// 
        /// **Response Fields:**
        /// - jobConnectionId: The ID of the job connection
        /// - otherParticipant: Information about the other person in the conversation
        ///   * id: User ID (UUID string)
        ///   * name: Full name (first name + last name)
        ///   * imageUrl: Profile image URL (null if not set)
        /// - messages: Array of last 20 messages ordered by sentAt (oldest first)
        ///   * id: Unique message ID
        ///   * content: Message text content (max 2000 characters)
        ///   * sentAt: UTC timestamp when message was sent
        ///   * isRead: Whether the message has been read
        ///   * readAt: UTC timestamp when message was read (null if not read)
        ///   * isMine: true if the authenticated user sent this message, false otherwise
        /// - canChat: Boolean indicating if users can send messages (true if connection is active and current time is before interaction end date)
        ///     
        /// </remarks>
        /// <response code="200">Chat loaded successfully with all messages and participant information</response>
        /// <response code="400">Bad request - Possible errors:
        /// - **JobConnectionNotFound** (Code: Message.JobConnectionNotFound): The specified job connection does not exist
        /// - **UnauthorizedMessage** (Code: Message.UnauthorizedMessage): User is not part of this job connection (not the worker or employer)
        /// </response>
        /// <response code="401">Unauthorized - User must be authenticated with a valid JWT token</response>
        [HttpGet("{jobConnectionId}")]
        [ProducesResponseType(typeof(Contracts.Message.Responses.ChatResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetChat(
            [FromRoute] int jobConnectionId,
            CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var result = await _messageService.GetChatAsync(userId!, jobConnectionId, cancellationToken);

            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Mark messages as read in a job connection
        /// </summary>
        /// <param name="request">Request containing job connection ID and array of message IDs to mark as read</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success status</returns>
        /// <remarks>
        /// **Marks specified messages as read for the authenticated user.**
        /// 
        /// **Validation Rules:**
        /// - JobConnectionId: Must be greater than 0
        /// - MessageIds: Cannot be null or empty, all IDs must be greater than 0
        /// 
        /// **Business Rules:**
        /// - User must be authenticated
        /// - User must be part of the job connection (worker or employer)
        /// - Only messages sent TO the user can be marked as read (not their own messages)
        /// - Messages must belong to the specified job connection
        /// - Already read messages are ignored (no error)
        /// - Sets IsRead to true and ReadAt to current UTC timestamp
        /// 
        /// **Use Cases:**
        /// - Mark messages as read when user opens/views the chat
        /// - Mark individual messages when they scroll into view
        /// - Bulk mark all unread messages when entering chat screen
        /// 
        /// Sample request:
        /// 
        ///     PUT /Messages/mark-as-read
        ///     {
        ///         "jobConnectionId": 5,
        ///         "messageIds": [101, 102, 103]
        ///     }
        /// 
        /// **Behavior:**
        /// - If no unread messages match the criteria, returns success (idempotent)
        /// - Only updates messages that are currently unread
        /// - Ignores message IDs that don't exist or don't belong to the connection
        /// - Cannot mark your own sent messages as read (they're always "read" by you)
        ///     
        /// </remarks>
        /// <response code="200">Messages marked as read successfully</response>
        /// <response code="400">Bad request - Possible errors:
        /// - **JobConnectionNotFound** (Code: Message.JobConnectionNotFound): The specified job connection does not exist
        /// - **UnauthorizedMessage** (Code: Message.UnauthorizedMessage): User is not part of this job connection
        /// </response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        [HttpPut("mark-as-read")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> MarkMessagesAsRead(
            [FromBody] MarkMessagesAsReadRequest request,
            CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var result = await _messageService.MarkMessagesAsReadAsync(userId!, request, cancellationToken);

            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }
    }
}
