namespace EduSphere.ViewModels;

public class RatingDisplayViewModel
{
    public int RatingId { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public int RatingValue { get; set; }
    public bool CanDelete { get; set; }
}

