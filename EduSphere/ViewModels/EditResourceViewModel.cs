using System.ComponentModel.DataAnnotations;

namespace EduSphere.ViewModels;

public class EditResourceViewModel
{
    [Required]
    public int ResourceId { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Subject { get; set; } = string.Empty;

    [Required, Url, MaxLength(500)]
    public string Url { get; set; } = string.Empty;
}

