using HireMe.Enums;

namespace HireMe.Contracts.WorkerDashboard
{
    public class WorkerApplicationReviewResponse
    {
        public int ApplicationId { get; set; }
        public string? Message { get; set; }
        public ApplicationStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? StatusChangedAt { get; set; }
        public JobDetailForWorkerResponse Job { get; set; } = null!;
    }

    public class JobDetailForWorkerResponse
    {
        public int JobId { get; set; }
        public string JobTitle { get; set; } = string.Empty;
        public decimal Salary { get; set; }
        public string GovernorateName { get; set; } = string.Empty;
        public int WorkingHoursPerDay { get; set; }
        public int WorkingDaysPerWeek { get; set; }
    }
}
