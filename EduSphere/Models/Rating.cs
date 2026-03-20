using System.ComponentModel.DataAnnotations;

namespace EduSphere.Models;

public class Rating
{
    [Key]
    public int RatingId { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public int ResourceId { get; set; }
    public Resource? Resource { get; set; }

    [Range(1, 5)]
    public int RatingValue { get; set; }

    // Feature 4
    public bool IsExpert { get; set; } = false;
}

