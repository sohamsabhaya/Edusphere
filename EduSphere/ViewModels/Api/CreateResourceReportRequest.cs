using System.ComponentModel.DataAnnotations;

namespace EduSphere.ViewModels.Api;

public class CreateResourceReportRequest
{
    [Required, MaxLength(300)]
    public string Reason { get; set; } = string.Empty;
}

