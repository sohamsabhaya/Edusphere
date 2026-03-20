using System.ComponentModel.DataAnnotations;

namespace EduSphere.Models;

public class Resource
{
    [Key]
    public int ResourceId { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Subject { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Url { get; set; } = string.Empty;

    public int UploadedBy { get; set; }
    public User? UploadedByUser { get; set; }

    public ResourceStatus Status { get; set; } = ResourceStatus.Pending;
    
    [MaxLength(500)]
    public string? RejectionReason { get; set; }

    public int Views { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Rating> Ratings { get; set; } = new List<Rating>();
    public ICollection<Bookmark> Bookmarks { get; set; } = new List<Bookmark>();
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
    public ICollection<ResourceReport> Reports { get; set; } = new List<ResourceReport>();

    // Features 1 & 4
    public bool UnderReview { get; set; } = false;
    public int UnderReviewCount { get; set; } = 0;
    public double Score { get; set; } = 0;
    public bool PendingExpertReview { get; set; } = false;
    public int ApprovedReportCount { get; set; } = 0;
    public bool ReportWarningIssued { get; set; } = false;
}

