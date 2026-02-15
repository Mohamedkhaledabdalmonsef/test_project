using HireMe.Enums;

namespace HireMe.Contracts.Report.Responses;

public record ReportDetailsResponse(
    int ReportId,
    string ReporterId,
    string ReportedId,
    string ReportedContent,
    TargetType TargetType,
    ReportStatus Status,
    bool? IsViolation,
    string? ViolationCategories,
    string? DetailedAnalysisInArabic,
    DateTime CreatedAt
);
