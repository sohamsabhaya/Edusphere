using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Controllers;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Security;
using EduSphere.ViewModels.Api;

namespace EduSphere.Controllers.Api;

[ApiController]
[Route("api/bookmarks")]
public class BookmarksApiController(ApplicationDbContext db) : ControllerBase
{
    private readonly ApplicationDbContext _db = db;

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    public async Task<IActionResult> ToggleBookmark(CreateBookmarkRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        var resourceExists = await _db.Resources.AnyAsync(r =>
            r.ResourceId == request.ResourceId && r.Status == ResourceStatus.Approved);

        if (!resourceExists)
        {
            return NotFound(new { message = "Resource not found." });
        }

        var existing = await _db.Bookmarks.FirstOrDefaultAsync(b =>
            b.UserId == userId.Value && b.ResourceId == request.ResourceId);

        var bookmarked = false;
        if (existing is null)
        {
            _db.Bookmarks.Add(new Bookmark
            {
                UserId = userId.Value,
                ResourceId = request.ResourceId
            });
            bookmarked = true;
        }
        else
        {
            _db.Bookmarks.Remove(existing);
        }

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = bookmarked ? "Bookmarked." : "Bookmark removed.",
            bookmarked
        });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpGet("{userId:int}")]
    public async Task<IActionResult> GetBookmarks(int userId)
    {
        var requesterId = User.GetUserId();
        if (!requesterId.HasValue)
        {
            return Unauthorized();
        }

        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        if (!isAdmin && requesterId.Value != userId)
        {
            return Forbid();
        }

        var bookmarks = await _db.Bookmarks
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .Include(b => b.Resource)
            .ThenInclude(r => r!.UploadedByUser)
            .Select(b => new
            {
                b.BookmarkId,
                b.ResourceId,
                b.CreatedAt,
                title = b.Resource != null ? b.Resource.Title : string.Empty,
                subject = b.Resource != null ? b.Resource.Subject : string.Empty,
                url = b.Resource != null ? b.Resource.Url : string.Empty,
                uploadedBy = b.Resource != null && b.Resource.UploadedByUser != null
                    ? b.Resource.UploadedByUser.Name
                    : "Unknown"
            })
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

        return Ok(bookmarks);
    }
}

