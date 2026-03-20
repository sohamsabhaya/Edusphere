using System.ComponentModel.DataAnnotations;

namespace EduSphere.Models;

public class ResourceReport
{
    [Key]
    public int ReportId { get; set; }

    public int ResourceId { get; set; }
    public Resource? Resource { get; set; }

    public int ReportedByUserId { get; set; }
    public User? ReportedByUser { get; set; }

    [Required, MaxLength(300)]
    public string Reason { get; set; } = string.Empty;

    public bool IsResolved { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Feature 1 & 4
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public bool IsExpertReport { get; set; } = false;
}

