using HireMe.Enums;

namespace HireMe.Contracts.Report;

public record CreateReportRequest(
    TargetType TargetType,
    int TargetId
);
