using EduSphere.Models;

namespace EduSphere.ViewModels;

public class ResourceListItemViewModel
{
    public int ResourceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string UploadedByName { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; }
    public int Views { get; set; }
    public double AverageRating { get; set; }
    public int BookmarkCount { get; set; }
    public double PopularityScore { get; set; }
    public ResourceStatus Status { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime? BookmarkedAt { get; set; }
    public bool PendingExpertReview { get; set; }
    public bool IsExpertReviewed { get; set; }
}

