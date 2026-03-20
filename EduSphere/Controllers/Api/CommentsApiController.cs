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
[Route("api/comments")]
public class CommentsApiController(ApplicationDbContext db) : ControllerBase
{
    private readonly ApplicationDbContext _db = db;

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    public async Task<IActionResult> CreateComment(CreateCommentRequest request)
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

        var comment = new Comment
        {
            UserId = userId.Value,
            ResourceId = request.ResourceId,
            CommentText = request.CommentText.Trim()
        };

        _db.Comments.Add(comment);
        await _db.SaveChangesAsync();

        return Ok(new { message = "Comment posted successfully." });
    }

    [HttpGet("{resourceId:int}")]
    public async Task<IActionResult> GetComments(int resourceId)
    {
        var resourceExists = await _db.Resources.AnyAsync(r =>
            r.ResourceId == resourceId && r.Status == ResourceStatus.Approved);

        if (!resourceExists)
        {
            return NotFound(new { message = "Resource not found." });
        }

        var comments = await _db.Comments
            .AsNoTracking()
            .Where(c => c.ResourceId == resourceId)
            .Include(c => c.User)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new
            {
                c.CommentId,
                c.CommentText,
                c.CreatedAt,
                user = c.User != null ? c.User.Name : "Unknown"
            })
            .ToListAsync();

        return Ok(comments);
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpDelete("{commentId:int}")]
    public async Task<IActionResult> DeleteComment(int commentId)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        var comment = await _db.Comments.FirstOrDefaultAsync(item => item.CommentId == commentId);
        if (comment is null)
        {
            return NotFound(new { message = "Comment not found." });
        }

        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        if (comment.UserId != userId.Value && !isAdmin)
        {
            return Forbid();
        }

        _db.Comments.Remove(comment);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

