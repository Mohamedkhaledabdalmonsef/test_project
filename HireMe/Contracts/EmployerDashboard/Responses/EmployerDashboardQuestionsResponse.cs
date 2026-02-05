namespace HireMe.Contracts.EmployerDashboard.Responses;

public class EmployerDashboardQuestionsResponse
{
    public int TotalQuestions { get; set; }
    public IEnumerable<EmployerDashboardQuestionItemResponse> Items { get; set; } = new List<EmployerDashboardQuestionItemResponse>();
}

public class EmployerDashboardQuestionItemResponse
{
    public WorkerDashboardSummaryResponse Worker { get; set; } = null!;
    public QuestionDashboardItemResponse Question { get; set; } = null!;
    public AnswerDashboardItemResponse? Answer { get; set; }
}

public class WorkerDashboardSummaryResponse
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
}

public class QuestionDashboardItemResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsUpdated { get; set; }
}

public class AnswerDashboardItemResponse
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsUpdated { get; set; }
}
