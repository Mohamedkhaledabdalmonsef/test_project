using HireMe.Contracts.JobConnection.Responses;

namespace HireMe.Contracts.WorkerDashboard;

public class WorkerDashboardResponse
{
    public required WorkerDashboardMode Mode { get; set; }
    public StillWorkingConnectionResponse? ActiveConnection { get; set; }
    public ApplicationStatistics? Applications { get; set; }
    public QuestionStatistics? Questions { get; set; }
}

public enum WorkerDashboardMode
{
    active,
    search,
    empty
}

public class ApplicationStatistics
{
    public int Total { get; set; }
    public int Pending { get; set; }
    public int Rejected { get; set; }
    public int Closed { get; set; }
    public int ChooseAnotherPerson { get; set; }
    public int Withdrawn { get; set; }
}

public class QuestionStatistics
{
    public int AnsweredQuestions { get; set; }
    public int UnansweredQuestions { get; set; }
}

