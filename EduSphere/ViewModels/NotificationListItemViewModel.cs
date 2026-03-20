namespace EduSphere.ViewModels;

public class NotificationListItemViewModel
{
    public int NotificationId { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool WasUnread { get; set; }
    public DateTime CreatedAt { get; set; }
}

