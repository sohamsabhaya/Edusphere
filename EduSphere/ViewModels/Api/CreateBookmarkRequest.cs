using System.ComponentModel.DataAnnotations;

namespace EduSphere.ViewModels.Api;

public class CreateBookmarkRequest
{
    [Required]
    public int ResourceId { get; set; }
}

