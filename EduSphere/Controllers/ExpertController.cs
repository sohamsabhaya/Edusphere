using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Security;
using EduSphere.ViewModels;

namespace EduSphere.Controllers;

[Authorize(AuthenticationSchemes = AuthSchemes.Student, Roles = nameof(UserRole.Expert))]
public class ExpertController(ApplicationDbContext db) : Controller
{
    private readonly ApplicationDbContext _db = db;
    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Challenge();

        var expert = await _db.Users
            .Include(u => u.ExpertSubjects)
            .ThenInclude(es => es.Subject)
            .FirstOrDefaultAsync(u => u.UserId == userId.Value);

        if (expert == null || expert.Role != UserRole.Expert) return Forbid();

        var expertSubjectNames = expert.ExpertSubjects
            .Where(es => es.Subject != null)
            .Select(es => es.Subject!.Name)
            .ToList();

        // 1. Pending Expert Review resources in my subjects (haven't reviewed yet)
        var pendingResources = await _db.Resources
            .Include(r => r.UploadedByUser)
            .Include(r => r.Ratings)
            .Include(r => r.Bookmarks)
            .Where(r => r.Status == ResourceStatus.Approved && 
                        r.PendingExpertReview &&
                        expertSubjectNames.Contains(r.Subject) &&
                        !r.Ratings.Any(rat => rat.UserId == userId.Value && rat.IsExpert))
            .OrderByDescending(r => r.UploadedAt)
            .ToListAsync();

        // 2. Resources rated by me
        var reviewedResources = await _db.Resources
            .Include(r => r.UploadedByUser)
            .Include(r => r.Ratings)
            .Include(r => r.Bookmarks)
            .Where(r => r.Status == ResourceStatus.Approved && 
                        r.Ratings.Any(rat => rat.UserId == userId.Value && rat.IsExpert))
            .OrderByDescending(r => r.UploadedAt)
            .ToListAsync();

        var model = new ExpertDashboardViewModel
        {
            MyExpertiseSubjects = expertSubjectNames,
            PendingReviews = pendingResources.Select(MapResourceListItem).ToList(),
            MyReviews = reviewedResources.Select(MapResourceListItem).ToList()
        };

        return View(model);
    }

    private ResourceListItemViewModel MapResourceListItem(Resource resource)
    {
        var totalWeight = resource.Ratings.Sum(r => r.IsExpert ? 1.5 : 1.0);
        var averageRating = totalWeight > 0 
            ? resource.Ratings.Sum(r => r.RatingValue * (r.IsExpert ? 1.5 : 1.0)) / totalWeight 
            : 0;
        var bookmarkCount = resource.Bookmarks.Count;

        return new ResourceListItemViewModel
        {
            ResourceId = resource.ResourceId,
            Title = resource.Title,
            Description = resource.Description,
            Subject = resource.Subject,
            Url = resource.Url,
            UploadedByName = resource.UploadedByUser?.Name ?? "Unknown",
            UploadedAt = resource.UploadedAt,
            Views = resource.Views,
            AverageRating = averageRating,
            BookmarkCount = bookmarkCount,
            PopularityScore = ((averageRating * 2.0) + bookmarkCount + resource.Views), 
            Status = resource.Status,
            RejectionReason = resource.RejectionReason,
            PendingExpertReview = resource.PendingExpertReview,
            IsExpertReviewed = resource.Ratings.Any(r => r.IsExpert)
        };
    }
}

