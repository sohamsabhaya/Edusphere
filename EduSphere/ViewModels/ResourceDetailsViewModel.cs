using EduSphere.Models;

namespace EduSphere.ViewModels;

public class ResourceDetailsViewModel
{
    public Resource Resource { get; set; } = null!;
    public double AverageRating { get; set; }
    public int BookmarkCount { get; set; }
    public bool IsBookmarked { get; set; }
    public int? CurrentUserRating { get; set; }
    public double PopularityScore { get; set; }
    public bool IsOwner { get; set; }
    public bool IsAdmin { get; set; }
    public List<CommentDisplayViewModel> Comments { get; set; } = [];
    public List<RatingDisplayViewModel> Ratings { get; set; } = [];
    public List<ResourceListItemViewModel> RelatedResources { get; set; } = [];
}

