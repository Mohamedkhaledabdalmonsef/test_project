namespace HireMe.Contracts.Job.Responses
{
    public class PagedJobsResponse
    {
        public IEnumerable<JobSummaryResponse> Jobs { get; set; } = new List<JobSummaryResponse>();
        public int TotalCount { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
        public bool HasPreviousPage { get; set; }
        public bool HasNextPage { get; set; }
    }
}
