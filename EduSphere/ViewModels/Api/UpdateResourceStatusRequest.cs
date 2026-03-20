using System.ComponentModel.DataAnnotations;
using EduSphere.Models;

namespace EduSphere.ViewModels.Api;

public class UpdateResourceStatusRequest
{
    [Required]
    public ResourceStatus? Status { get; set; }

    [MaxLength(500)]
    public string? RejectionReason { get; set; }
}

