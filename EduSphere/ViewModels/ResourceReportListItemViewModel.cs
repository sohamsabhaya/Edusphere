namespace EduSphere.ViewModels;

public class ResourceReportListItemViewModel
{
    public int ReportId { get; set; }
    public int ResourceId { get; set; }
    public string ResourceTitle { get; set; } = string.Empty;
    public string ReportedByName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsExpertReport { get; set; }
}

