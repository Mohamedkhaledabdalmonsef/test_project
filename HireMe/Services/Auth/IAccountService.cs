using HireMe.Contracts.Account.Requests;
using HireMe.Contracts.Account.Responses;
using HireMe.CustomErrors;
using HireMe.CustomResult;
using HireMe.Enums;
using HireMe.Helpers;
using HireMe.Models;
using HireMe.Persistence;
using HireMe.SeedingData;
using Mapster;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace HireMe.Services
{
    public interface IAccountService
    {
        Task<Result<UserProfileResponse>> GetUserProfileAsync(string userId);

        Task<Result> UpdateProfileAsync(string userId, UpdateProfileRequest request);

    }

    public class AccountService : IAccountService
    {


        private readonly UserManager<ApplicationUser> _userManager;
        private readonly AppDbContext _context;
        private readonly ILogger<AccountService> _logger;

        public AccountService(AppDbContext context, UserManager<ApplicationUser> userManager, ILogger<AccountService> logger)
        {
            _userManager = userManager;
            _context = context;
            _logger = logger;
        }


        public async Task<Result<UserProfileResponse>> GetUserProfileAsync(string userId)
        {
            var user = await _userManager.Users
                .Where(u => u.Id == userId)
                .AsNoTracking()
                .SingleAsync();

            var userRoles = await _userManager.GetRolesAsync(user);
            var userType = GetUserTypeFromRoles(userRoles);

            var userProfile = user.Adapt<UserProfileResponse>();
            userProfile.UserType = userType;

            _logger.LogInformation("User profile retrieved for user ID: {UserId}", userId);

            return Result.Success(userProfile);

        }

        public async Task<Result> UpdateProfileAsync(string userId, UpdateProfileRequest request)
        {

            await _context.Users
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(x => x.FirstName, request.FirstName)
                    .SetProperty(x => x.LastName, request.LastName));

            _logger.LogInformation("User profile updated for user ID: {UserId}", userId);

            return Result.Success();
        }

        private UserType GetUserTypeFromRoles(IEnumerable<string> roles)
        {
            if (roles.Contains(DefaultRoles.Worker))
            {
                return UserType.Worker;
            }
            else if (roles.Contains(DefaultRoles.Employer))
            {
                return UserType.Employer;
            }
            
            return UserType.UnDefined;
        }

    }
}
