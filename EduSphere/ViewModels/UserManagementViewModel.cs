using EduSphere.Models;

namespace EduSphere.ViewModels;

public class UserManagementViewModel
{
    public List<UserManagementListItemViewModel> Users { get; set; } = [];
}

public class UserManagementListItemViewModel
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    public int UploadedResourceCount { get; set; }
    public DateTime JoinDate { get; set; }
}

