using System.ComponentModel.DataAnnotations.Schema;

namespace HireMe.Models
{
    public class Message : BaseEntity
    {
        public string Content { get; set; } = string.Empty;
        public DateTime SentAt { get; set; } = DateTime.UtcNow;
        public bool IsRead { get; set; } = false;
        public DateTime? ReadAt { get; set; }

        [ForeignKey(nameof(Sender))]
        public string SenderId { get; set; } = string.Empty;
        public ApplicationUser? Sender { get; set; }

        [ForeignKey(nameof(JobConnection))]
        public int JobConnectionId { get; set; }
        public JobConnection? JobConnection { get; set; }

        
    }
}
