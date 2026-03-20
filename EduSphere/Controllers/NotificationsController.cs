using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Security;
using EduSphere.Services;
using EduSphere.ViewModels;

namespace EduSphere.Controllers;

[Authorize(AuthenticationSchemes = AuthSchemes.Student)]
public class NotificationsController(
    ApplicationDbContext db,
    INotificationService notificationService) : Controller
{
    private readonly ApplicationDbContext _db = db;
    private readonly INotificationService _notificationService = notificationService;

    [HttpGet("/Notifications")]
    public async Task<IActionResult> Index()
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var notifications = await _db.Notifications
            .Where(notification => notification.UserId == userId.Value)
            .OrderByDescending(notification => notification.CreatedAt)
            .ToListAsync();

        var model = notifications
            .Select(notification => new NotificationListItemViewModel
            {
                NotificationId = notification.NotificationId,
                Message = notification.Message,
                WasUnread = !notification.IsRead,
                CreatedAt = notification.CreatedAt
            })
            .ToList();

        await _notificationService.MarkAllReadAsync(userId.Value);

        return View(model);
    }

    [HttpGet("/api/notifications/unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized(new { message = "Authentication is required." });
        }

        var unreadNotifications = await _notificationService.GetUnreadAsync(userId.Value);
        return Ok(new { count = unreadNotifications.Count });
    }
}

