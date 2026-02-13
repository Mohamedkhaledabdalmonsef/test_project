using FluentValidation;
using HireMe.Contracts.Job.Requests;
using HireMe.Enums;

namespace HireMe.Contracts.Job.Validations
{
    public class JobFilterRequestValidator : AbstractValidator<JobFilterRequest>
    {
        private const int MaxWorkDaysBitmask = 127; // 2^7 - 1 (all 7 days)
        private const int MaxPostedWithinDays = 365; // Maximum 1 year
        private const int MinSearchKeywordLength = 2; // Minimum search length
        private const int MaxGovernorateId = 27; // Total number of Egyptian governorates

        public JobFilterRequestValidator()
        {
            // Pagination Validation
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1)
                .WithMessage("Page number must be at least 1.");

            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, 100)
                .WithMessage("Page size must be between 1 and 100.");

            // Salary Range Validation
            RuleFor(x => x)
                .Must(x => !x.MinSalary.HasValue || !x.MaxSalary.HasValue || x.MinSalary <= x.MaxSalary)
                .WithMessage("Minimum salary cannot be greater than maximum salary.")
                .WithName("SalaryRange");

            RuleFor(x => x.MinSalary)
                .GreaterThanOrEqualTo(0)
                .When(x => x.MinSalary.HasValue)
                .WithMessage("Minimum salary must be zero or a positive value.");

            RuleFor(x => x.MinSalary)
                .Must(salary => salary == null || decimal.Round(salary.Value, 2) == salary.Value)
                .When(x => x.MinSalary.HasValue)
                .WithMessage("Minimum salary must have at most 2 decimal places.");

            RuleFor(x => x.MaxSalary)
                .GreaterThanOrEqualTo(0)
                .When(x => x.MaxSalary.HasValue)
                .WithMessage("Maximum salary must be zero or a positive value.");

            RuleFor(x => x.MaxSalary)
                .Must(salary => salary == null || decimal.Round(salary.Value, 2) == salary.Value)
                .When(x => x.MaxSalary.HasValue)
                .WithMessage("Maximum salary must have at most 2 decimal places.");

            // Working Hours Per Day Validation
            RuleFor(x => x)
                .Must(x => !x.MinWorkingHoursPerDay.HasValue || !x.MaxWorkingHoursPerDay.HasValue || x.MinWorkingHoursPerDay <= x.MaxWorkingHoursPerDay)
                .WithMessage("Minimum working hours per day cannot be greater than maximum.")
                .WithName("WorkingHoursPerDayRange");

            RuleFor(x => x.MinWorkingHoursPerDay)
                .InclusiveBetween(1, 24)
                .When(x => x.MinWorkingHoursPerDay.HasValue)
                .WithMessage("Minimum working hours per day must be between 1 and 24.");

            RuleFor(x => x.MaxWorkingHoursPerDay)
                .InclusiveBetween(1, 24)
                .When(x => x.MaxWorkingHoursPerDay.HasValue)
                .WithMessage("Maximum working hours per day must be between 1 and 24.");

            // Working Days Per Week Validation
            RuleFor(x => x)
                .Must(x => !x.MinWorkingDaysPerWeek.HasValue || !x.MaxWorkingDaysPerWeek.HasValue || x.MinWorkingDaysPerWeek <= x.MaxWorkingDaysPerWeek)
                .WithMessage("Minimum working days per week cannot be greater than maximum.")
                .WithName("WorkingDaysPerWeekRange");

            RuleFor(x => x.MinWorkingDaysPerWeek)
                .InclusiveBetween(1, 7)
                .When(x => x.MinWorkingDaysPerWeek.HasValue)
                .WithMessage("Minimum working days per week must be between 1 and 7.");

            RuleFor(x => x.MaxWorkingDaysPerWeek)
                .InclusiveBetween(1, 7)
                .When(x => x.MaxWorkingDaysPerWeek.HasValue)
                .WithMessage("Maximum working days per week must be between 1 and 7.");

            // Specific Work Days Bitmask Validation
            RuleFor(x => x.SpecificWorkDays)
                .InclusiveBetween(1, MaxWorkDaysBitmask)
                .When(x => x.SpecificWorkDays.HasValue)
                .WithMessage($"Specific work days bitmask must be between 1 and {MaxWorkDaysBitmask}.");

            // Mutual Exclusion: Working Days Range vs Specific Days
            RuleFor(x => x)
                .Must(x => !x.SpecificWorkDays.HasValue || 
                          (!x.MinWorkingDaysPerWeek.HasValue && !x.MaxWorkingDaysPerWeek.HasValue))
                .WithMessage("Cannot use both working days range filters (MinWorkingDaysPerWeek/MaxWorkingDaysPerWeek) and SpecificWorkDays filter together. Please use only one approach.")
                .WithName("WorkingDaysFilterMutualExclusion");

            // Posted Within Days Validation
            RuleFor(x => x.PostedWithinDays)
                .InclusiveBetween(1, MaxPostedWithinDays)
                .When(x => x.PostedWithinDays.HasValue)
                .WithMessage($"Posted within days must be between 1 and {MaxPostedWithinDays} days.");

            // Employer Rating Validation
            RuleFor(x => x.MinEmployerRating)
                .InclusiveBetween(0, 5)
                .When(x => x.MinEmployerRating.HasValue)
                .WithMessage("Minimum employer rating must be between 0 and 5.");

            RuleFor(x => x.MinEmployerRating)
                .Must(rating => rating == null || decimal.Round(rating.Value, 1) == rating.Value)
                .When(x => x.MinEmployerRating.HasValue)
                .WithMessage("Minimum employer rating must have at most 1 decimal place (e.g., 4.5).");

            // Search Keyword Validation
            RuleFor(x => x.SearchKeyword)
                .Must(keyword => !string.IsNullOrWhiteSpace(keyword))
                .When(x => x.SearchKeyword != null)
                .WithMessage("Search keyword cannot be empty or whitespace only.");

            RuleFor(x => x.SearchKeyword)
                .MinimumLength(MinSearchKeywordLength)
                .When(x => !string.IsNullOrWhiteSpace(x.SearchKeyword))
                .WithMessage($"Search keyword must be at least {MinSearchKeywordLength} characters.");

            RuleFor(x => x.SearchKeyword)
                .MaximumLength(200)
                .When(x => !string.IsNullOrWhiteSpace(x.SearchKeyword))
                .WithMessage("Search keyword cannot exceed 200 characters.");

            // Enum Validation
            RuleFor(x => x.Gender)
                .IsInEnum()
                .When(x => x.Gender.HasValue)
                .WithMessage("Invalid gender value.");

            RuleFor(x => x.ShiftType)
                .IsInEnum()
                .When(x => x.ShiftType.HasValue)
                .WithMessage("Invalid shift type value.");

            RuleFor(x => x.SortBy)
                .IsInEnum()
                .When(x => x.SortBy.HasValue)
                .WithMessage("Invalid sort by value.");

            RuleFor(x => x.SortOrder)
                .IsInEnum()
                .WithMessage("Invalid sort order value.");

            RuleFor(x => x.GovernorateId)
                .InclusiveBetween(1, MaxGovernorateId)
                .When(x => x.GovernorateId.HasValue)
                .WithMessage($"Governorate ID must be between 1 and {MaxGovernorateId}.");
        }
    }
}
