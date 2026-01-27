namespace HireMe.Contracts.EmployerDashboard.Responses
{
    public class EmployerDashboardResponse
    {
        public List<PublishedJobCardResponse> PublishedJobs { get; set; } = new();
    }
}
