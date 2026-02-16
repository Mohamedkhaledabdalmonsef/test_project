using System.Security.Claims;
using HireMe.Consts;
using HireMe.Contracts.Account.Requests;
using HireMe.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Identity.Client;

namespace HireMe.Controllers
{
    /// <summary>
    /// Manages user account operations including profile management, password operations, and profile image handling.
    /// All endpoints require authentication.
    /// </summary>
    [Route("me")]
    [ApiController]
    [Authorize]
    [EnableRateLimiting(RateLimiters.UserLimit)]
    public class AccountsController : ControllerBase
    {
        private readonly IAccountService _accountService;
        private readonly IImageProfileService _imageProfileService;
        private readonly IPasswordService _passwordService;
        public AccountsController(IAccountService accountService, IImageProfileService imageProfileService, IPasswordService passwordService)
        {
            _accountService = accountService;
            _imageProfileService = imageProfileService;
            _passwordService = passwordService;
        }


        /// <summary>
        /// Retrieves the authenticated user's profile information.
        /// </summary>
        /// <returns>User profile information</returns>
        /// <response code="200">Returns UserProfileResponse with user's details including email, username, first name, last name, password status, profile image URL, rating information, and user type</response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     GET /me
        ///     Headers: Authorization: Bearer {token}
        ///
        /// Sample response:
        ///
        ///     {
        ///       "email": "user@example.com",
        ///       "userName": "user@example.com",
        ///       "firstName": "John",
        ///       "lastName": "Doe",
        ///       "hasPassword": true,
        ///       "imageProfileUrl": "https://example.com/images/profile.jpg",
        ///       "averageRating": 4.5,
        ///       "totalRatingsCount": 10,
        ///       "userType": 2
        ///     }
        /// </remarks>
        [HttpGet("")]
        public async Task<IActionResult> GetUserProfile()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _accountService.GetUserProfileAsync(userId!);
            return Ok(result.Value);
        }

        /// <summary>
        /// Updates the authenticated user's profile information.
        /// </summary>
        /// <param name="request">Profile update request containing first name and last name</param>
        /// <returns>No content on success</returns>
        /// <response code="204">Profile updated successfully</response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     PUT /me
        ///     Headers: Authorization: Bearer {token}
        ///     {
        ///       "firstName": "John",
        ///       "lastName": "Doe"
        ///     }
        /// </remarks>
        [HttpPut("")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            await _accountService.UpdateProfileAsync(userId!, request);
            return NoContent();
        }

        /// <summary>
        /// Changes the authenticated user's password.
        /// </summary>
        /// <param name="request">Password change request containing current password and new password</param>
        /// <returns>No content on success</returns>
        /// <response code="204">Password changed successfully</response>
        /// <response code="400">Returns error when password change fails</response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     PUT /me/change-password
        ///     Headers: Authorization: Bearer {token}
        ///     {
        ///       "currentPassword": "OldPassword123!",
        ///       "newPassword": "NewPassword123!"
        ///     }
        ///
        /// Possible errors:
        /// - **User.NoPasswordSet**: This account does not have a password. Please set a password before attempting to change it
        /// - **User.InvalidCredentials**: Invalid Email Or Password (current password is incorrect)
        /// </remarks>
        [HttpPut("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _passwordService.ChangePasswordAsync(userId!, request);

            return result.IsSuccess ? NoContent() : BadRequest(result.Error);

        }

        /// <summary>
        /// Sets a password for accounts created via OAuth (e.g., Google login) that don't have a password.
        /// </summary>
        /// <param name="request">Password set request containing the new password</param>
        /// <returns>No content on success</returns>
        /// <response code="204">Password set successfully</response>
        /// <response code="400">Returns error when operation fails</response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     PUT /me/set-password
        ///     Headers: Authorization: Bearer {token}
        ///     {
        ///       "password": "NewPassword123!"
        ///     }
        ///
        /// Possible errors:
        /// - **User.PasswordAlreadySet**: This account already has a password. Please use the change password option instead
        /// </remarks>
        [HttpPut("set-password")]
        public async Task<IActionResult> SetPassword([FromBody] SetPasswordRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _passwordService.SetPasswordAsync(userId!, request);
            return result.IsSuccess ? NoContent() : BadRequest(result.Error);
        }

        /// <summary>
        /// Uploads or updates the authenticated user's profile image.
        /// </summary>
        /// <param name="imageProfileRequest">Image file to upload (multipart/form-data)</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>URL of the uploaded image</returns>
        /// <response code="200">Returns the URL of the uploaded profile image</response>
        /// <response code="400">Returns error when upload fails</response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /me/profile-image
        ///     Headers: Authorization: Bearer {token}
        ///     Content-Type: multipart/form-data
        ///     Form Data:
        ///       image: [binary file data]
        ///
        /// Sample response:
        ///
        ///     "https://example.com/images/profiles/user-profile-image.jpg"
        ///
        /// Possible errors:
        /// - **Image.TooLarge**: Image is too large to upload, max size is {MaxFileSizeInMB} MB
        /// - **Image.InvalidExtension**: Invalid image extension, Only Extension Allowed are {AllowedExtensions}
        /// </remarks>
        [HttpPost("profile-image")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadProfileImage([FromForm]ImageProfileRequest imageProfileRequest, CancellationToken cancellationToken = default)
        {
           var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

           var result = await _imageProfileService.UploadProfileImageAsync(userId, imageProfileRequest.Image, cancellationToken);

           return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Deletes the authenticated user's profile image.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success message</returns>
        /// <response code="200">Profile image deleted successfully</response>
        /// <response code="400">Returns error when deletion fails</response>
        /// <response code="401">Unauthorized - User must be authenticated</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     DELETE /me/profile-image
        ///     Headers: Authorization: Bearer {token}
        ///
        /// Possible errors:
        /// - **Image.NoProfile**: You do not have a profile image to remove
        /// </remarks>
        [HttpDelete("profile-image")]
        public async Task<IActionResult> DeleteProfileImage(CancellationToken cancellationToken = default)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var result = await _imageProfileService.RemoveProfileImageAsync(userId, cancellationToken);

            return result.IsSuccess ? Ok("Deleted successfully") : BadRequest(result.Error);
        }

    }
}
