using EduSphere.Models;

namespace EduSphere.ViewModels;

public class AdminResourceListViewModel
{
    public IReadOnlyList<ResourceListItemViewModel> Resources { get; set; } = [];
    public ResourceStatus SelectedStatus { get; set; } = ResourceStatus.Approved;
    public bool IsDefaultApprovedFilter { get; set; } = true;
    public int? UploadedBy { get; set; }
    public string? UploaderName { get; set; }
    public PaginationViewModel Pagination { get; set; } = new();
}

