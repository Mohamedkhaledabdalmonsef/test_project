using System.Security.Claims;
using HireMe.Cache;
using HireMe.Consts;
using HireMe.Contracts.Account.Requests;
using HireMe.Contracts.Auth.Requests;
using HireMe.Contracts.Auth.Responses;
using HireMe.CustomErrors;
using HireMe.Helpers;
using HireMe.Models;
using HireMe.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;


namespace HireMe.Controllers
{
    /// <summary>
    /// Handles authentication and authorization operations including login, registration, password management, and OAuth.
    /// </summary>
    [Route("[controller]")]
    [ApiController]
    [EnableRateLimiting(RateLimiters.IpLimit)]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly ITokenService _tokenService;
        private readonly IPasswordService _passwordService;
        private readonly IRegistrationService _registrationService;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ITemporarySessionStore _temporarySessionStore;

        public AuthController(IAuthService authService, SignInManager<ApplicationUser> signInManager, ITokenService tokenService, IPasswordService passwordService, IRegistrationService registrationService, ITemporarySessionStore temporarySessionStore)
        {
            _authService = authService;
            _signInManager = signInManager;
            _tokenService = tokenService;
            _passwordService = passwordService;
            _registrationService = registrationService;
            _temporarySessionStore = temporarySessionStore;
        }

        /// <summary>
        /// Authenticates a user with email and password.
        /// </summary>
        /// <param name="request">Login credentials containing email and password</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Authentication response with user details and tokens</returns>
        /// <response code="200">Returns AuthResponse with user details, JWT token, and refresh token</response>
        /// <response code="400">Returns error when authentication fails</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/login
        ///     {
        ///        "email": "user@example.com",
        ///        "password": "Password123!"
        ///     }
        ///
        /// Possible errors:
        /// - **User.InvalidCredentials**: Invalid Email Or Password
        /// - **User.EmailNotConfirmed**: Your Email Is Not Confirmed, Please Confirm Your Email To Proceed
        /// - **User.LockedOut**: Your account has been locked due to multiple failed login attempts. Please try again later
        /// - **User.ExternalLogin**: This account is linked to an external provider. Please login using Google instead of email and password
        /// </remarks>
        [HttpPost("login")]
        public async Task<IActionResult> LogIn([FromBody] LoginRequest request, CancellationToken cancellationToken)
        {
            var result = await _authService.LoginAsync(request.email, request.password, cancellationToken);

            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Refreshes an expired access token using a valid refresh token.
        /// </summary>
        /// <param name="request">Refresh token request containing the expired access token and refresh token</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>New authentication response with fresh tokens</returns>
        /// <response code="200">Returns AuthResponse with new JWT token and refresh token</response>
        /// <response code="400">Returns error when refresh token is invalid or expired</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/refresh
        ///     {
        ///        "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
        ///        "refreshToken": "CfDJ8P..."
        ///     }
        ///
        /// Possible errors:
        /// - **Token.Invalid**: Invalid Token or Expired
        /// </remarks>
        [HttpPost("refresh")]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
        {
            var result = await _tokenService.GetRefreshTokenAsync(request.token, request.RefreshToken, cancellationToken);

            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Revokes a refresh token to log out a user from a specific device.
        /// </summary>
        /// <param name="Request">Refresh token request containing the token pair to revoke</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>No content on success</returns>
        /// <response code="204">Refresh token revoked successfully</response>
        /// <response code="400">Returns error when token is invalid</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/revoke-refresh-token
        ///     {
        ///        "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
        ///        "refreshToken": "CfDJ8P..."
        ///     }
        ///
        /// Possible errors:
        /// - **Token.Invalid**: Invalid Token or Expired
        /// </remarks>
        [HttpPost("revoke-refresh-token")]
        public async Task<IActionResult> RevokeRefreshToken([FromBody] RefreshTokenRequest Request, CancellationToken cancellationToken)
        {
            var result = await _tokenService.RevokeRefreshTokenAsync(Request.token, Request.RefreshToken, cancellationToken);

            return result.IsSuccess ? NoContent() : BadRequest(result.Error);
        }


        /// <summary>
        /// Registers a new user account.
        /// </summary>
        /// <param name="request">Registration details including name, email, user type, and password</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success message</returns>
        /// <response code="200">User registered successfully. Confirmation email sent</response>
        /// <response code="400">Returns error when registration fails</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/register
        ///     {
        ///        "firstName": "John",
        ///        "lastName": "Doe",
        ///        "email": "john.doe@example.com",
        ///        "userType": 1,
        ///        "password": "SecurePassword123!"
        ///     }
        ///
        /// UserType values:
        /// - 0: Undefined
        /// - 1: Employer
        /// - 2: Worker
        ///
        /// Possible errors:
        /// - **User.DuplicatedEmail**: This Email Is Already Registered, Please Use Another Email
        /// - **User.RegisterFailed**: Registration failed. Please try again later
        /// </remarks>
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
        {
            var result = await _registrationService.RegisterAsync(request, cancellationToken);

            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }

        /// <summary>
        /// Confirms a user's email address using the confirmation code sent via email.
        /// </summary>
        /// <param name="request">Confirmation request containing userId and code</param>
        /// <returns>Success message</returns>
        /// <response code="200">Email Confirmed Successfully</response>
        /// <response code="400">Returns error when confirmation fails</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     GET /Auth/confirm-email?UserId=abc123&amp;Code=CfDJ8P...
        ///
        /// Possible errors:
        /// - **User.InvalidCode**: The Code You Entered Is Invalid, Please Try Again
        /// - **User.DuplicatedConfirmation**: You Have Already Confirmed Your Email, No Need To Confirm Again
        /// - **User.UserNotFound**: User not found
        /// </remarks>
        [HttpGet("confirm-email")]
        public async Task<IActionResult> ConfirmEmail([FromQuery] ConfirmEmailRequest request)
        {
            var result = await _registrationService.ConfirmEmailAsync(request);

            return result.IsSuccess ? Ok("Email Confirmed Successfully") : BadRequest(result.Error);
        }

        /// <summary>
        /// Resends the email confirmation link to a user's email address.
        /// </summary>
        /// <param name="request">Request containing the user's email address</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success message</returns>
        /// <response code="200">Confirmation email sent successfully</response>
        /// <response code="400">Returns error when operation fails</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/resend-confirmation-email
        ///     {
        ///        "email": "user@example.com"
        ///     }
        ///
        /// Possible errors:
        /// - **User.UserNotFound**: User not found
        /// - **User.DuplicatedConfirmation**: You Have Already Confirmed Your Email, No Need To Confirm Again
        /// </remarks>
        [HttpPost("resend-confirmation-email")]
        public async Task<IActionResult> ResendConfirmationEmail([FromBody] ResendConfirmationEmailRequest request, CancellationToken cancellationToken)
        {
            var result = await _registrationService.ResendConfirmationEmailAsync(request);
            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }



        /// <summary>
        /// Sends a password reset email to the user's email address.
        /// </summary>
        /// <param name="request">Request containing the user's email address</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success message</returns>
        /// <response code="200">Reset Password Email Sent Successfully</response>
        /// <response code="400">Returns error when operation fails</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/forget-password
        ///     {
        ///        "email": "user@example.com"
        ///     }
        ///
        /// Possible errors:
        /// - **User.UserNotFound**: User not found
        /// - **User.ExternalLogin**: This account is linked to an external provider. Please login using Google instead of email and password
        /// </remarks>
        [HttpPost("forget-password")]
        public async Task<IActionResult> ForgetPassword([FromBody] ForgetPasswordRequest request, CancellationToken cancellationToken)
        {
            var result = await _passwordService.SendResetPasswordEmailAsync(request.Email);

            return result.IsSuccess ? Ok("Rset Password Email Sent Successfully") : BadRequest(result.Error);
        }

        /// <summary>
        /// Resets a user's password using the reset code sent via email.
        /// </summary>
        /// <param name="request">Reset password request containing email, code, and new password</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Success message</returns>
        /// <response code="200">Password reset successfully</response>
        /// <response code="400">Returns error when reset fails</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/reset-password
        ///     {
        ///        "email": "user@example.com",
        ///        "code": "CfDJ8P...",
        ///        "newPassword": "NewSecurePassword123!"
        ///     }
        ///
        /// Possible errors:
        /// - **User.UserNotFound**: User not found
        /// - **User.InvalidCode**: The Code You Entered Is Invalid, Please Try Again
        /// </remarks>
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
        {
            var result = await _passwordService.ResetPasswordAsync(request);

            return result.IsSuccess ? Ok() : BadRequest(result.Error);
        }



        /// <summary>
        /// Initiates Google OAuth authentication flow.
        /// </summary>
        /// <param name="returnUrl">Optional URL to return to after authentication</param>
        /// <returns>Redirect to Google authentication</returns>
        /// <response code="302">Redirects to Google OAuth consent screen</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     GET /Auth/google?returnUrl=/dashboard
        ///
        /// This endpoint redirects the user to Google's OAuth consent screen.
        /// After authentication, Google will redirect back to the callback URL.
        /// </remarks>
        [HttpGet("google")]
        [AllowAnonymous]
        public IActionResult GoogleLogin([FromQuery] string? returnUrl = null)
        {
            var redirectUrl = Url.ActionLink(nameof(GoogleLoginCallback), values: new { returnUrl });
            var props = _signInManager.ConfigureExternalAuthenticationProperties(GoogleDefaults.AuthenticationScheme, redirectUrl);
            return Challenge(props, GoogleDefaults.AuthenticationScheme);
        }

        /// <summary>
        /// Handles the callback from Google OAuth authentication.
        /// </summary>
        /// <param name="returnUrl">Optional URL to return to after authentication</param>
        /// <returns>Authentication response with user details and tokens, or user type selection required response</returns>
        /// <response code="200">Returns AuthResponse with JWT tokens OR UserTypeSelectionRequiredResponse for new users</response>
        /// <response code="400">Returns error when Google authentication fails</response>
        /// <remarks>
        /// This endpoint is called by Google after the user grants or denies permission.
        /// For existing users with roles, it returns JWT tokens immediately.
        /// For new users, it returns a session ID and requires user type selection.
        ///
        /// Possible errors:
        /// - **ExternalAuth.AuthenticationFailed**: External authentication failed. Please try again
        /// - **ExternalAuth.UserEmailNotFound**: User email not found in external provider claims
        /// - **ExternalAuth.UserEmailNotVerified**: Your Google account email is not verified
        /// </remarks>
        [HttpGet("signin-google")]
        public async Task<IActionResult> GoogleLoginCallback([FromQuery] string? returnUrl = null)
        {
            var result = await _authService.GoogleLoginAsync(HttpContext);
            
            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Authenticates a user via Google Sign-In for mobile apps.
        /// </summary>
        /// <param name="request">Google ID token from mobile SDK</param>
        /// <returns>Authentication response with user details and tokens, or user type selection required response</returns>
        /// <response code="200">Returns AuthResponse with JWT tokens OR UserTypeSelectionRequiredResponse for new users</response>
        /// <response code="400">Returns error when Google ID token is invalid</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/google-mobile
        ///     {
        ///        "idToken": "eyJhbGciOiJSUzI1NiIsImtpZCI6..."
        ///     }
        ///
        /// Mobile apps should use Google Sign-In SDK to obtain the ID token, then send it to this endpoint.
        /// For existing users with roles, it returns JWT tokens immediately.
        /// For new users, it returns a session ID and requires user type selection.
        ///
        /// Possible errors:
        /// - **ExternalAuth.InvalidGoogleToken**: Invalid Google ID token
        /// - **ExternalAuth.UserEmailNotVerified**: Google account email is not verified
        /// </remarks>
        [HttpPost("google-mobile")]
        [AllowAnonymous]
        public async Task<IActionResult> GoogleMobileLogin([FromBody] GoogleMobileLoginRequest request)
        {
            var result = await _authService.GoogleMobileLoginAsync(request.IdToken);
            
            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        /// <summary>
        /// Completes Google registration by selecting a user type.
        /// </summary>
        /// <param name="request">Session ID and selected user type</param>
        /// <returns>Authentication response with user details and tokens</returns>
        /// <response code="200">Returns AuthResponse with user details, JWT token, and refresh token</response>
        /// <response code="400">Returns error when session is invalid or expired</response>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /Auth/complete-google-registration
        ///     {
        ///        "sessionId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
        ///        "userType": 1
        ///     }
        ///
        /// UserType values:
        /// - 1: Employer
        /// - 2: Worker
        ///
        /// This endpoint must be called after receiving UserTypeSelectionRequiredResponse from google or google-mobile endpoints.
        /// The session expires after 10 minutes.
        ///
        /// Possible errors:
        /// - **ExternalAuth.InvalidOrExpiredSession**: Session has expired or is invalid
        /// - **ExternalAuth.UserTypeSelectionRequired**: User type is undefined or invalid
        /// </remarks>
        [HttpPost("complete-google-registration")]
        [AllowAnonymous]
        public async Task<IActionResult> CompleteGoogleRegistration([FromBody] CompleteGoogleRegistrationRequest request)
        {
            var result = await _authService.CompleteGoogleRegistrationAsync(request.SessionId, request.UserType);
            
            return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
        }

        [HttpGet("test")]
        public IActionResult Test()
        {
            throw new NotImplementedException();
            return Ok("Auth Controller is working!");
        }



    }
}

