using EduSphere.ViewModels;
using EduSphere.Models;

namespace EduSphere.ViewModels;

public class ExpertDashboardViewModel
{
    public List<ResourceListItemViewModel> PendingReviews { get; set; } = new();
    public List<ResourceListItemViewModel> MyReviews { get; set; } = new();
    public List<string> MyExpertiseSubjects { get; set; } = new();
}

