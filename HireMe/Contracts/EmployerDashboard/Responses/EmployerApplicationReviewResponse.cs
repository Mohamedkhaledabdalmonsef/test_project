using HireMe.Enums;

namespace HireMe.Contracts.EmployerDashboard.Responses
{
    public class EmployerApplicationReviewResponse
    {
        public int ApplicationId { get; set; }
        public string? Message { get; set; }
        public ApplicationStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? StatusChangedAt { get; set; }
        public WorkerDetailForEmployerResponse Worker { get; set; } = null!;
    }

    public class WorkerDetailForEmployerResponse
    {
        public string WorkerId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public double AverageRating { get; set; }
        public int TotalRatingsCount { get; set; }
    }
}
