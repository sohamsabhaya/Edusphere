using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Controllers;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Security;
using EduSphere.Services;
using EduSphere.ViewModels.Api;

namespace EduSphere.Controllers.Api;

[ApiController]
[Route("api/admin")]
[Authorize(AuthenticationSchemes = AuthSchemes.Admin, Roles = nameof(UserRole.Admin))]
public class AdminApiController(
    ApplicationDbContext db,
    INotificationService notificationService) : ControllerBase
{
    private readonly ApplicationDbContext _db = db;
    private readonly INotificationService _notificationService = notificationService;

    [HttpPatch("resources/{id:int}/status")]
    public async Task<IActionResult> UpdateResourceStatus(int id, UpdateResourceStatusRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (request.Status is not ResourceStatus.Approved and not ResourceStatus.Rejected)
        {
            return BadRequest(new { message = "Status must be Approved or Rejected." });
        }

        var normalizedReason = NormalizeOptionalReason(request.RejectionReason, 500);
        if (normalizedReason is null && !string.IsNullOrWhiteSpace(request.RejectionReason))
        {
            return BadRequest(new { message = "Rejection reason cannot exceed 500 characters." });
        }

        var resource = await _db.Resources.FirstOrDefaultAsync(item => item.ResourceId == id);
        if (resource is null)
        {
            return NotFound(new { message = "Resource not found." });
        }

        resource.Status = request.Status.Value;
        resource.RejectionReason = request.Status == ResourceStatus.Rejected ? normalizedReason : null;

        await _db.SaveChangesAsync();

        if (resource.Status == ResourceStatus.Approved)
        {
            await _notificationService.CreateAsync(
                resource.UploadedBy,
                $"Your resource \"{resource.Title}\" has been approved!");
        }
        else
        {
            await _notificationService.CreateAsync(
                resource.UploadedBy,
                BuildRejectionNotification(resource.Title, normalizedReason));
        }

        return Ok(new
        {
            message = "Resource status updated.",
            resourceId = resource.ResourceId,
            status = resource.Status,
            resource.RejectionReason
        });
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _db.Users
            .AsNoTracking()
            .Include(user => user.UploadedResources)
            .OrderBy(user => user.Name)
            .ToListAsync();

        return Ok(users.Select(user => new
        {
            user.UserId,
            user.Name,
            user.Email,
            role = user.Role,
            user.IsActive,
            uploadedResourceCount = user.UploadedResources.Count,
            joinDate = user.JoinedAt
        }));
    }

    [HttpPatch("users/{id:int}")]
    public async Task<IActionResult> UpdateUser(int id, UpdateUserRequest request)
    {
        if (request.Role is not null)
        {
            return BadRequest(new { message = "Role changes are disabled. Only activation status can be updated." });
        }

        if (request.IsActive is null)
        {
            return BadRequest(new { message = "Specify the active status to update." });
        }

        var user = await _db.Users.FirstOrDefaultAsync(item => item.UserId == id);
        if (user is null)
        {
            return NotFound(new { message = "User not found." });
        }

        var currentUserId = User.GetUserId();
        if (currentUserId == id && request.IsActive.HasValue)
        {
            return Conflict(new { message = "You cannot modify your own active status." });
        }

        if (request.IsActive.HasValue)
        {
            user.IsActive = request.IsActive.Value;
        }

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "User updated.",
            userId = user.UserId,
            user.Name,
            user.Email,
            role = user.Role,
            user.IsActive
        });
    }

    private static string BuildRejectionNotification(string title, string? rejectionReason)
    {
        var message = $"Your resource \"{title}\" was rejected.";
        if (!string.IsNullOrWhiteSpace(rejectionReason))
        {
            message = $"{message} {rejectionReason}";
        }

        return message;
    }

    private static string? NormalizeOptionalReason(string? reason, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return null;
        }

        var normalizedReason = reason.Trim();
        return normalizedReason.Length > maxLength ? null : normalizedReason;
    }
}

