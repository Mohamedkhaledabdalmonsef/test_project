using HireMe.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HireMe.Persistence.Configurations;

public class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.HasKey(r => r.Id);

        builder.Property(r => r.ReporterId)
            .IsRequired();

        builder.Property(r => r.ReportedId)
            .IsRequired();

        builder.Property(r => r.TargetType)
            .IsRequired()
            .HasComment("Type of entity being reported (Job, Message, etc.)");

        builder.Property(r => r.TargetId)
            .IsRequired()
            .HasComment("ID of the reported entity");

        builder.Property(r => r.ReportedContent)
            .IsRequired()
            .HasMaxLength(5000)
            .HasComment("Snapshot of content at time of report");

        builder.Property(r => r.Status)
            .IsRequired()
            .HasDefaultValue(Enums.ReportStatus.Pending)
            .HasComment("Current status of the report");

        // LLM Analysis fields
        builder.Property(r => r.IsViolation)
            .HasComment("LLM's decision on whether content violates policies");

        builder.Property(r => r.ConfidenceScore)
            .HasComment("LLM confidence score (0-1)");

        builder.Property(r => r.ViolationCategories)
            .HasMaxLength(500)
            .HasComment("Comma-separated list of violation categories");

        builder.Property(r => r.DetailedAnalysisInArabic)
            .HasMaxLength(2000)
            .HasComment("Detailed Arabic analysis for user display");

        builder.Property(r => r.ReviewedAt)
            .HasComment("When the report was processed by the system");

        // Relationships
        builder.HasOne(r => r.Reporter)
            .WithMany()
            .HasForeignKey(r => r.ReporterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Reported)
            .WithMany()
            .HasForeignKey(r => r.ReportedId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for efficient queries
        builder.HasIndex(r => r.Status)
            .HasDatabaseName("IX_Report_Status");

        builder.HasIndex(r => r.CreatedAt)
            .HasDatabaseName("IX_Report_CreatedAt");

        builder.HasIndex(r => new { r.Status, r.CreatedAt })
            .HasDatabaseName("IX_Report_Status_CreatedAt")
            .HasFilter("[Status] = 0"); // Optimize for pending reports

        builder.HasIndex(r => r.IsViolation)
            .HasDatabaseName("IX_Report_IsViolation");

        builder.HasIndex(r => new { r.TargetType, r.TargetId })
            .HasDatabaseName("IX_Report_Target");

        builder.HasIndex(r => r.ReporterId)
            .HasDatabaseName("IX_Report_ReporterId");

        builder.HasIndex(r => r.ReportedId)
            .HasDatabaseName("IX_Report_ReportedId");
    }
}
