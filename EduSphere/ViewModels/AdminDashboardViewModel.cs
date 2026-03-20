namespace EduSphere.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalUsers { get; set; }
    public int TotalResources { get; set; }
    public int PendingResources { get; set; }
    public int UnresolvedReports { get; set; }
    public DateTime? OldestPending { get; set; }
    public int SubmittedToday { get; set; }
    public List<ResourceListItemViewModel> PendingItems { get; set; } = [];
}

