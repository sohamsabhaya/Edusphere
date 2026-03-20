using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EduSphere.Hubs;

/// <summary>
/// SignalR hub for real-time notifications.
/// Each connected browser tab is a separate connection.
/// IHubContext&lt;NotificationHub&gt; lets server code push to users by UserId.
/// </summary>
[Authorize] // Syllabus: use built-in [Authorize] so both admin & student cookies can connect
public class NotificationHub : Hub
{
    // No custom methods needed - server pushes, client listens.
    // Hub.Context.UserIdentifier is automatically set from ClaimTypes.NameIdentifier
    // which your cookie auth already sets in AccountController.
}

