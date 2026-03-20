using System.ComponentModel.DataAnnotations;

namespace EduSphere.Models;

public class User
{
    [Key]
    public int UserId { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(255)]
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Student;
    public bool IsActive { get; set; } = true;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Resource> UploadedResources { get; set; } = new List<Resource>();
    public ICollection<Rating> Ratings { get; set; } = new List<Rating>();
    public ICollection<Bookmark> Bookmarks { get; set; } = new List<Bookmark>();
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<ResourceReport> ResourceReports { get; set; } = new List<ResourceReport>();

    // Features 1 & 5
    public int WarningCount { get; set; } = 0;
    public bool IsDeactivated { get; set; } = false;
    public int UnderReviewCount { get; set; } = 0;
    public bool IsApprovedExpert { get; set; } = false;
    public string CredentialDescription { get; set; } = string.Empty;
    public ICollection<ExpertSubject> ExpertSubjects { get; set; } = new List<ExpertSubject>();
}

