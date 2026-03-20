using System.ComponentModel.DataAnnotations;

namespace EduSphere.ViewModels;

public class UploadResourceViewModel
{
    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string SelectedSubject { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? NewSubject { get; set; }

    [Required, Url, MaxLength(500)]
    public string Url { get; set; } = string.Empty;
}

