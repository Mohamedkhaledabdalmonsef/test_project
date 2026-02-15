using System.ComponentModel.DataAnnotations.Schema;
using HireMe.Enums;

namespace HireMe.Models;

public class Report : BaseEntity
{
    // Who is reporting
    [ForeignKey(nameof(Reporter))]
    public string ReporterId { get; set; } = string.Empty;
    public ApplicationUser? Reporter { get; set; }

    // Who is being reported
    [ForeignKey(nameof(Reported))]
    public string ReportedId { get; set; } = string.Empty;
    public ApplicationUser? Reported { get; set; }

    // What is being reported
    public TargetType TargetType { get; set; }
    public int TargetId { get; set; }
    public string ReportedContent { get; set; } = string.Empty; // Store snapshot of content

    // Status
    public ReportStatus Status { get; set; } = ReportStatus.Pending;

    // LLM Analysis Results
    public bool? IsViolation { get; set; } // LLM's decision
    public double? ConfidenceScore { get; set; } // 0-1 confidence level
    public string? ViolationCategories { get; set; } // Comma-separated violation types
    public string? DetailedAnalysisInArabic { get; set; } // Detailed Arabic analysis for user display
    public DateTime? ReviewedAt { get; set; } // When the report was processed
}
