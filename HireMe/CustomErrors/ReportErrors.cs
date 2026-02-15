using HireMe.CustomResult;

namespace HireMe.CustomErrors;

public static class ReportErrors
{
    public static readonly Error TargetNotFound = 
        new("Report.TargetNotFound", "The reported content does not exist.");

    public static readonly Error DuplicateReport = 
        new("Report.DuplicateReport", "You have already reported this content.");

    public static readonly Error ReportNotFound = 
        new("Report.NotFound", "Report not found.");

    public static readonly Error InvalidTargetType = 
        new("Report.InvalidTargetType", "Invalid target type specified.");

    public static readonly Error EmptyContent = 
        new("Report.EmptyContent", "Content is empty and cannot be reported.");

    public static readonly Error ContentTooShort = 
        new("Report.ContentTooShort", "Content is too short to be reported. Minimum 3 characters required.");

    public static readonly Error CannotReportOwnContent = 
        new("Report.CannotReportOwnContent", "You cannot report your own content.");

    public static readonly Error Unauthorized = 
        new("Report.Unauthorized", "You are not authorized to view this report.");
}
