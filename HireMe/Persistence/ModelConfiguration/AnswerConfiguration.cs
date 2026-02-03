using HireMe.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HireMe.Persistence.ModelConfiguration
{
    public class AnswerConfiguration : IEntityTypeConfiguration<Answer>
    {
        public void Configure(EntityTypeBuilder<Answer> builder)
        {
            builder.HasOne(a => a.Question)
                .WithOne(q => q.Answer)
                .HasForeignKey<Answer>(a => a.QuestionId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(a => a.Employer)
                .WithMany()
                .HasForeignKey(a => a.EmployerId)
                .OnDelete(DeleteBehavior.Cascade);

            // Create a filtered unique index on QuestionId that only applies to non-deleted records
            // This allows multiple soft-deleted answers for the same question while maintaining
            // uniqueness for active answers
            builder.HasIndex(a => a.QuestionId)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");
        }
    }
}
