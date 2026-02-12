using System.Security.Claims;
using System.Text;
using Google.Apis.Auth;
using HireMe.Authentication;
using HireMe.Cache;
using HireMe.Contracts.Account.Requests;
using HireMe.Contracts.Auth.Requests;
using HireMe.Contracts.Auth.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.EmailSettings;
using HireMe.Enums;
using HireMe.Helpers;
using HireMe.Models;
using Mapster;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace HireMe.Services
{
    public interface IAuthService
    {
        Task<Result<AuthResponse>> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

        Task<Result<GoogleLoginResponse>> GoogleLoginAsync(HttpContext httpContext);

        Task<Result<GoogleLoginResponse>> GoogleMobileLoginAsync(string idToken);

        Task<Result<AuthResponse>> CompleteGoogleRegistrationAsync(string sessionId, UserType userType);

    }

    public class AuthService : IAuthService
    {

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<AuthService> _logger;
        private readonly ITemporarySessionStore _temporarySessionStore;
        private readonly IAuthServiceHelper _authServiceHelper;
        private readonly IUserCreationHelper _userCreationHelper;
        private readonly IConfiguration _configuration;
        private readonly IGoogleAuthContext _googleAuthContext;
        public AuthService(UserManager<ApplicationUser> userManager,
            ILogger<AuthService> logger,
            SignInManager<ApplicationUser> signInManager,
            ITemporarySessionStore temporarySessionStore,
            IAuthServiceHelper authServiceHelper,
            IUserCreationHelper userCreationHelper,
            IConfiguration configuration,
            IGoogleAuthContext googleAuthContext)
        {
            _userManager = userManager;
            _logger = logger;
            _signInManager = signInManager;
            _temporarySessionStore = temporarySessionStore;
            _authServiceHelper = authServiceHelper;
            _userCreationHelper = userCreationHelper;
            _configuration = configuration;
            _googleAuthContext = googleAuthContext;
        }

        public async Task<Result<AuthResponse>> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
        {

            _logger.LogInformation("Starting Login process for user with email {Email}", email);

            var user = await _userManager.FindByEmailAsync(email);

            if (user is null)
            {
                _logger.LogWarning("Authentication failed: User with email {Email} not found", email);
                return Result.Failure<AuthResponse>(UserError.InvalidCredentials);
            }

            if (user.PasswordHash is null)
            {
                _logger.LogWarning("Authentication failed: User with email {Email} has no password (External Login)", email);
                return Result.Failure<AuthResponse>(UserError.ExternalLogin);
            }

            //if (!user.EmailConfirmed)
            //{
            //    _logger.LogWarning("Authentication failed: User with email {Email} is not confirmed", email);
            //    return Result.Failure<AuthResponse>(UserError.EmailNotConfirmed);
            //}

            var result = await _signInManager.PasswordSignInAsync(user, password, false, lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                _logger.LogWarning("Authentication failed: User with email {Email} is locked out", email);
                return Result.Failure<AuthResponse>(UserError.LockedOut);
            }

            if (!result.Succeeded)
            {
                _logger.LogWarning("Authentication failed: Invalid password for user with email {Email}", email);
                return Result.Failure<AuthResponse>(UserError.InvalidCredentials);
            }

            var authResponse = await _authServiceHelper.GenerateAuthResponseAsync(user);

            _logger.LogInformation("Authentication Success for user with email {Email}", email);

            return Result.Success(authResponse);
        }

        public async Task<Result<GoogleLoginResponse>> GoogleLoginAsync(HttpContext httpContext)
        {
            var result = await httpContext.AuthenticateAsync(GoogleDefaults.AuthenticationScheme);
            if (!result.Succeeded)
            {
                _logger.LogWarning("External authentication failed.");
                return Result.Failure<GoogleLoginResponse>(ExternalAuthError.AuthenticationFailed);
            }


            var claims = result.Principal!.Claims;

            var email = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;


            var emailVerifiedClaim = claims.FirstOrDefault(c => c.Type == "email_verified")?.Value;

            bool.TryParse(emailVerifiedClaim, out bool emailVerified);

            if (email is null)
            {
                _logger.LogWarning("External authentication failed: user email not found in claims.");
                return Result.Failure<GoogleLoginResponse>(ExternalAuthError.UserEmailNotFound);
            }

            if (!emailVerified)
            {
                _logger.LogWarning("External authentication failed: user email not verified.");
                return Result.Failure<GoogleLoginResponse>(ExternalAuthError.UserEmailNotVerified);
            }

            _logger.LogInformation("Starting External Login Using Google For Email : {email}", email);

            var user = await _userManager.FindByEmailAsync(email!);

            if (user == null)
            {
                // New user - create temporary session for type selection
                var sessionId = Guid.NewGuid().ToString();
                var givenName = claims.FirstOrDefault(c => c.Type == ClaimTypes.GivenName)?.Value ?? string.Empty;
                var surname = claims.FirstOrDefault(c => c.Type == ClaimTypes.Surname)?.Value ?? string.Empty;

                var googleData = new GoogleLoginData
                {
                    Email = email,
                    EmailVerified = emailVerified,
                    GivenName = givenName,
                    Surname = surname
                };

                await _temporarySessionStore.StoreGoogleLoginSession(sessionId, googleData, TimeSpan.FromMinutes(10));

                _logger.LogInformation("Created temporary session {SessionId} for new user {Email}", sessionId, email);

                return Result.Success(new GoogleLoginResponse
                {
                    UserTypeSelection = new UserTypeSelectionRequiredResponse
                    {
                        SessionId = sessionId,
                        Email = googleData.Email,
                        FirstName = googleData.GivenName,
                        LastName = googleData.Surname,
                        Message = "Please select your user type to complete registration."
                    }
                });
            }

            // Existing user - check if they have a role
            var roles = await _userManager.GetRolesAsync(user);
            if (roles.Count == 0)
            {
                // User exists but has no role - treat as incomplete registration
                var sessionId = Guid.NewGuid().ToString();
                var givenName = claims.FirstOrDefault(c => c.Type == ClaimTypes.GivenName)?.Value ?? string.Empty;
                var surname = claims.FirstOrDefault(c => c.Type == ClaimTypes.Surname)?.Value ?? string.Empty;

                var googleData = new GoogleLoginData
                {
                    Email = email,
                    EmailVerified = emailVerified,
                    GivenName = givenName,
                    Surname = surname
                };

                await _temporarySessionStore.StoreGoogleLoginSession(sessionId, googleData, TimeSpan.FromMinutes(10));

                _logger.LogWarning("User {Email} exists but has no role assigned", email);

                return Result.Success(new GoogleLoginResponse
                {
                    UserTypeSelection = new UserTypeSelectionRequiredResponse
                    {
                        SessionId = sessionId,
                        Email = googleData.Email,
                        FirstName = googleData.GivenName,
                        LastName = googleData.Surname,
                        Message = "Please select your user type to complete registration."
                    }
                });
            }

            var authResponse = await _authServiceHelper.GenerateAuthResponseAsync(user);

            _logger.LogInformation("Web Google login successful for {Email}", email);

            return Result.Success(new GoogleLoginResponse
            {
                Auth = authResponse
            });

        }

        public async Task<Result<GoogleLoginResponse>> GoogleMobileLoginAsync(string idToken)
        {
            try
            {
                _logger.LogInformation("Starting Mobile Google Login with ID token validation");

                var validationSettings = new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { _configuration["Authentication:Google:ClientId"]! }
                };

                var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, validationSettings);

                if (!payload.EmailVerified)
                {
                    _logger.LogWarning("Mobile Google authentication failed: email not verified");
                    return Result.Failure<GoogleLoginResponse>(ExternalAuthError.UserEmailNotVerified);
                }

                _logger.LogInformation("Mobile Google Login for email: {Email}", payload.Email);

                var user = await _userManager.FindByEmailAsync(payload.Email);

                if (user == null)
                {
                    // New user - create temporary session for type selection
                    var sessionId = Guid.NewGuid().ToString();
                    var googleData = new GoogleLoginData
                    {
                        Email = payload.Email,
                        EmailVerified = payload.EmailVerified,
                        GivenName = payload.GivenName ?? string.Empty,
                        Surname = payload.FamilyName ?? string.Empty
                    };

                    await _temporarySessionStore.StoreGoogleLoginSession(sessionId, googleData, TimeSpan.FromMinutes(10));

                    _logger.LogInformation("Created temporary session {SessionId} for new user {Email}", sessionId, payload.Email);

                    return Result.Success(new GoogleLoginResponse
                    {
                        UserTypeSelection = new UserTypeSelectionRequiredResponse
                        {
                            SessionId = sessionId,
                            Email = googleData.Email,
                            FirstName = googleData.GivenName,
                            LastName = googleData.Surname,
                            Message = "Please select your user type to complete registration."
                        }
                    });
                }

                // Existing user - check if they have a role
                var roles = await _userManager.GetRolesAsync(user);
                if (roles.Count == 0)
                {
                    // User exists but has no role - treat as incomplete registration
                    var sessionId = Guid.NewGuid().ToString();
                    var googleData = new GoogleLoginData
                    {
                        Email = payload.Email,
                        EmailVerified = payload.EmailVerified,
                        GivenName = payload.GivenName ?? string.Empty,
                        Surname = payload.FamilyName ?? string.Empty
                    };

                    await _temporarySessionStore.StoreGoogleLoginSession(sessionId, googleData, TimeSpan.FromMinutes(10));

                    _logger.LogWarning("User {Email} exists but has no role assigned", payload.Email);

                    return Result.Success(new GoogleLoginResponse
                    {
                        UserTypeSelection = new UserTypeSelectionRequiredResponse
                        {
                            SessionId = sessionId,
                            Email = googleData.Email,
                            FirstName = googleData.GivenName,
                            LastName = googleData.Surname,
                            Message = "Please select your user type to complete registration."
                        }
                    });
                }

                // Generate token for existing user with role
                var authResponse = await _authServiceHelper.GenerateAuthResponseAsync(user);

                _logger.LogInformation("Mobile Google login successful for {Email}", payload.Email);

                return Result.Success(new GoogleLoginResponse
                {
                    Auth = authResponse
                });
            }
            catch (InvalidJwtException ex)
            {
                _logger.LogWarning(ex, "Invalid Google ID token");
                return Result.Failure<GoogleLoginResponse>(ExternalAuthError.InvalidGoogleToken);
            }
        }

        public async Task<Result<AuthResponse>> CompleteGoogleRegistrationAsync(string sessionId, UserType userType)
        {
            _logger.LogInformation("Attempting to complete Google registration for session {SessionId}", sessionId);

            var googleData = await _temporarySessionStore.GetGoogleLoginSession(sessionId);

            if (googleData == null)
            {
                _logger.LogWarning("Invalid or expired session {SessionId}", sessionId);
                return Result.Failure<AuthResponse>(ExternalAuthError.InvalidOrExpiredSession);
            }

            // Check if user was created in the meantime (race condition)
            var existingUser = await _userManager.FindByEmailAsync(googleData.Email);
            if (existingUser != null)
            {
                await _temporarySessionStore.RemoveAsync(sessionId);

                var roles = await _userManager.GetRolesAsync(existingUser);
                if (roles.Count == 0)
                {
                    // User exists but still has no role - shouldn't happen but handle it
                    _logger.LogWarning("User {Email} exists but has no role during registration completion", googleData.Email);
                    return Result.Failure<AuthResponse>(ExternalAuthError.UserTypeSelectionRequired);
                }

                _logger.LogInformation("User {Email} already exists, generating token", googleData.Email);
                var authResponse = await _authServiceHelper.GenerateAuthResponseAsync(existingUser);
                return Result.Success(authResponse);
            }

            // Create new user
            var newUser = new ApplicationUser
            {
                Email = googleData.Email,
                UserName = googleData.Email,
                FirstName = googleData.GivenName,
                LastName = googleData.Surname,
                EmailConfirmed = true
            };

            var createResult = await _userCreationHelper.CreateUserCoreAsync(newUser, userType, password: null);

            if (!createResult.IsSuccess)
            {
                _logger.LogError("Failed to create user {Email}: {Error}", googleData.Email, createResult.Error.code);
                return Result.Failure<AuthResponse>(createResult.Error);
            }

            // Remove session after successful creation
            await _temporarySessionStore.RemoveAsync(sessionId);

            var createdUser = createResult.Value;
            var finalAuthResponse = await _authServiceHelper.GenerateAuthResponseAsync(createdUser);

            _logger.LogInformation("Successfully completed Google registration for {Email} with UserType {UserType}", googleData.Email, userType);

            return Result.Success(finalAuthResponse);
        }



    }
}
