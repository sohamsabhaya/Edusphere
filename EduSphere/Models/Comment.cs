using System.ComponentModel.DataAnnotations;

namespace EduSphere.Models;

public class Comment
{
    [Key]
    public int CommentId { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public int ResourceId { get; set; }
    public Resource? Resource { get; set; }

    [Required]
    public string CommentText { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

