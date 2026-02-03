namespace HireMe.Contracts.WorkerDashboard;

public class WorkerDashboardQuestionsResponse
{
    public int totalQuestions { get; set;}
    public IEnumerable<WorkerDashboardQuestionItemResponse> items { get; set; }
}

public class WorkerDashboardQuestionItemResponse
{
   public  JobDashboardSummaryResponse Job { get; set; }
   public  QuestionDashboardSummaryResponse Question { get; set; }
    public  AnswerDashboardSummaryResponse? Answer { get; set; }
    public QuestionsActionResponse Actions { get; set; }
}
public class AnswerDashboardSummaryResponse
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsUpdated { get; set; }
}
public class QuestionDashboardSummaryResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsUpdated { get; set; }
}
public class JobDashboardSummaryResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal Salary { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsUpdated { get; set; }
}

public class QuestionsActionResponse
{
    public bool canUpdate { get; set; }
    public bool canDelete { get; set; }
}

