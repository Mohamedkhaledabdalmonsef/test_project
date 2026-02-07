using HireMe.Enums;

namespace HireMe.Models;

public class Notification : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    
    // JSON string for additional data (e.g., jobId, applicationId, etc.)
    public string? Data { get; set; }
    
    // Related entity ID (job, application, message, etc.)
    public int? RelatedEntityId { get; set; }
    
    public bool IsRead { get; set; } = false;
}
