using System.ComponentModel.DataAnnotations;

namespace EduSphere.Models;

public class Bookmark
{
    [Key]
    public int BookmarkId { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public int ResourceId { get; set; }
    public Resource? Resource { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

