namespace EduSphere.ViewModels;

public class ResourceIndexViewModel
{
    public IReadOnlyList<ResourceListItemViewModel> Resources { get; set; } = [];
    public IReadOnlyList<string> Subjects { get; set; } = [];
    public string? SelectedSubject { get; set; }
    public string? Query { get; set; }
    public PaginationViewModel Pagination { get; set; } = new();
}

