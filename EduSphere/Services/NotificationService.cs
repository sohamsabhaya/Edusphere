using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Hubs;
using EduSphere.Models;

namespace EduSphere.Services;

public class NotificationService(ApplicationDbContext db, IHubContext<NotificationHub> hubContext) : INotificationService
{
    private readonly ApplicationDbContext _db = db;
    private readonly IHubContext<NotificationHub> _hubContext = hubContext;

    public async Task CreateAsync(int userId, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        var normalizedMessage = message.Trim();
        if (normalizedMessage.Length > 300)
        {
            normalizedMessage = normalizedMessage[..300];
        }

        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Message = normalizedMessage
        });

        await _db.SaveChangesAsync();
        
        // After saving to DB, also push real-time to any open browser tabs
        await PushRealTimeAsync(userId, normalizedMessage);
    }

    public async Task PushRealTimeAsync(int userId, string message)
    {
        // Clients.User targets ALL connections (tabs) for this userId
        // This is thread-safe — SignalR manages concurrent connections
        await _hubContext.Clients
            .User(userId.ToString())
            .SendAsync("ReceiveNotification", message);
    }

    public Task<List<Notification>> GetUnreadAsync(int userId) =>
        _db.Notifications
            .AsNoTracking()
            .Where(notification => notification.UserId == userId && !notification.IsRead)
            .OrderByDescending(notification => notification.CreatedAt)
            .ToListAsync();

    public async Task MarkAllReadAsync(int userId)
    {
        var unreadNotifications = await _db.Notifications
            .Where(notification => notification.UserId == userId && !notification.IsRead)
            .ToListAsync();

        if (unreadNotifications.Count == 0)
        {
            return;
        }

        foreach (var notification in unreadNotifications)
        {
            notification.IsRead = true;
        }

        await _db.SaveChangesAsync();
    }
}

