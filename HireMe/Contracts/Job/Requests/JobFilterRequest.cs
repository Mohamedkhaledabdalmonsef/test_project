using HireMe.Enums;

namespace HireMe.Contracts.Job.Requests
{
    public class JobFilterRequest
    {
        // Location Filters
        public int? GovernorateId { get; set; }

        // Gender Preference Filter
        public PreferredGender? Gender { get; set; }

        // Salary Filters (Range)
        public decimal? MinSalary { get; set; }
        public decimal? MaxSalary { get; set; }

        // Working Hours Per Day Filters (Range OR Exact)
        public int? MinWorkingHoursPerDay { get; set; }
        public int? MaxWorkingHoursPerDay { get; set; }

        /// <summary>
        /// Filter jobs by the count of working days per week (e.g., 3-5 days).
        /// Cannot be used together with SpecificWorkDays.
        /// Example: MinWorkingDaysPerWeek=3, MaxWorkingDaysPerWeek=5 finds jobs with 3 to 5 working days.
        /// </summary>
        public int? MinWorkingDaysPerWeek { get; set; }
        public int? MaxWorkingDaysPerWeek { get; set; }

        /// <summary>
        /// Filter jobs by specific days of the week using bitmask.
        /// Cannot be used together with MinWorkingDaysPerWeek/MaxWorkingDaysPerWeek.
        /// Bitmask values: Saturday=1, Sunday=2, Monday=4, Tuesday=8, Wednesday=16, Thursday=32, Friday=64
        /// Example: Saturday(1) + Monday(4) + Wednesday(16) = 21 finds jobs on Sat, Mon, Wed.
        /// </summary>
        public int? SpecificWorkDays { get; set; }

        // Accommodation Filter
        public bool? HasAccommodation { get; set; }

        // Shift Type Filter
        public ShiftType? ShiftType { get; set; }

        // Job Freshness Filter
        public int? PostedWithinDays { get; set; }

        // Employer Rating Filter
        public decimal? MinEmployerRating { get; set; }

        // Search Filter
        public string? SearchKeyword { get; set; }

        // Pagination
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;

        // Sorting
        public JobSortBy? SortBy { get; set; }
        public SortOrder SortOrder { get; set; } = SortOrder.Descending;
    }
}
