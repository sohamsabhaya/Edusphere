using EduSphere.Models;

namespace EduSphere.ViewModels;

public class ProfileViewModel
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public List<ResourceListItemViewModel> UploadedResources { get; set; } = [];
    public List<ResourceListItemViewModel> BookmarkedResources { get; set; } = [];
    public int TotalRatingsGiven { get; set; }
    public double AverageRatingGiven { get; set; }
}

