using HireMe.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HireMe.Persistence.ModelConfiguration
{
    public class MessageConfiguration : IEntityTypeConfiguration<Message>
    {
        public void Configure(EntityTypeBuilder<Message> builder)
        {
            // Primary Key
            builder.HasKey(m => m.Id);

            // Properties
            builder.Property(m => m.Content)
                .IsRequired()
                .HasMaxLength(2000)
                .HasComment("Message content with max 2000 characters");

            builder.Property(m => m.SenderId)
                .IsRequired()
                .HasMaxLength(450);

            builder.Property(m => m.SentAt)
                .IsRequired()
                .HasDefaultValueSql("GETUTCDATE()")
                .HasComment("UTC timestamp when message was sent");

            builder.Property(m => m.IsRead)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(m => m.ReadAt)
                .HasComment("UTC timestamp when message was read");

            builder.Property(m => m.JobConnectionId)
                .IsRequired();

            // Relationships
            builder.HasOne(m => m.JobConnection)
                .WithMany(jc => jc.Messages)
                .HasForeignKey(m => m.JobConnectionId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_Message_JobConnection");

            builder.HasOne(m => m.Sender)
                .WithMany()
                .HasForeignKey(m => m.SenderId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Message_Sender");

            // Indexes for performance optimization
            // Most common query: Get messages by JobConnectionId ordered by SentAt
            builder.HasIndex(m => new { m.JobConnectionId, m.SentAt })
                .HasDatabaseName("IX_Message_JobConnection_SentAt")
                .HasFilter("[IsDeleted] = 0");

            // Query unread messages by JobConnection
            builder.HasIndex(m => new { m.JobConnectionId, m.IsRead, m.SentAt })
                .HasDatabaseName("IX_Message_JobConnection_IsRead_SentAt")
                .HasFilter("[IsDeleted] = 0 AND [IsRead] = 0");

            // Query messages by sender
            builder.HasIndex(m => new { m.SenderId, m.SentAt })
                .HasDatabaseName("IX_Message_Sender_SentAt")
                .HasFilter("[IsDeleted] = 0");

            // Composite index for JobConnection with sender
            builder.HasIndex(m => new { m.JobConnectionId, m.SenderId, m.SentAt })
                .HasDatabaseName("IX_Message_JobConnection_Sender")
                .HasFilter("[IsDeleted] = 0");

            // Index for soft delete queries
            builder.HasIndex(m => m.IsDeleted)
                .HasDatabaseName("IX_Message_IsDeleted");
        }
    }
}
