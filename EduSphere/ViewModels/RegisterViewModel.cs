using System.ComponentModel.DataAnnotations;

namespace EduSphere.ViewModels;

public class RegisterViewModel
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), MinLength(8)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password))]
    public string ConfirmPassword { get; set; } = string.Empty;

    public string Role { get; set; } = "Student";
    public List<int> ExpertSubjects { get; set; } = new();
    public string? CredentialDescription { get; set; }
}

