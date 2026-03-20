using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Controllers;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Security;

namespace EduSphere.Controllers.Api;

[ApiController]
[Route("api/users")]
[Authorize(AuthenticationSchemes = AuthSchemes.Student)]
public class UsersApiController(ApplicationDbContext db) : ControllerBase
{
    private readonly ApplicationDbContext _db = db;

    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser()
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == userId.Value);

        if (user is null)
        {
            return NotFound(new { message = "User not found." });
        }

        return Ok(new
        {
            userId = user.UserId,
            name = user.Name,
            email = user.Email,
            role = user.Role,
            isActive = user.IsActive
        });
    }

    [HttpGet("me/resources")]
    public async Task<IActionResult> GetMyResources()
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        var resources = await _db.Resources
            .AsNoTracking()
            .Include(resource => resource.Ratings)
            .Include(resource => resource.Bookmarks)
            .Where(resource => resource.UploadedBy == userId.Value)
            .OrderByDescending(resource => resource.UploadedAt)
            .ToListAsync();

        return Ok(resources.Select(resource => new
        {
            resource.ResourceId,
            resource.Title,
            resource.Description,
            resource.Subject,
            resource.Url,
            status = resource.Status,
            resource.RejectionReason,
            resource.Views,
            resource.UploadedAt,
            averageRating = resource.Ratings.Count == 0 ? 0 : resource.Ratings.Average(rating => rating.RatingValue),
            bookmarks = resource.Bookmarks.Count
        }));
    }

    [HttpGet("me/bookmarks")]
    public async Task<IActionResult> GetMyBookmarks()
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        var bookmarks = await _db.Bookmarks
            .AsNoTracking()
            .Where(bookmark =>
                bookmark.UserId == userId.Value &&
                bookmark.Resource != null &&
                bookmark.Resource.Status == ResourceStatus.Approved)
            .OrderByDescending(bookmark => bookmark.CreatedAt)
            .Select(bookmark => new
        {
            bookmark.BookmarkId,
            bookmark.ResourceId,
            bookmarkedAt = bookmark.CreatedAt,
            title = bookmark.Resource!.Title,
            description = bookmark.Resource.Description,
            subject = bookmark.Resource.Subject,
            url = bookmark.Resource.Url,
            uploadedBy = bookmark.Resource.UploadedByUser != null
                ? bookmark.Resource.UploadedByUser.Name
                : "Unknown",
            views = bookmark.Resource.Views,
            averageRating = bookmark.Resource.Ratings
                .Select(rating => (double?)rating.RatingValue)
                .Average() ?? 0,
            bookmarks = bookmark.Resource.Bookmarks.Count
        })
            .ToListAsync();

        return Ok(bookmarks);
    }
}

