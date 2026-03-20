using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Services;
using EduSphere.ViewModels;

namespace EduSphere.Controllers;

public class HomeController(
    ApplicationDbContext db,
    IRecommendationService recommendationService) : Controller
{
    private readonly ApplicationDbContext _db = db;
    private readonly IRecommendationService _recommendationService = recommendationService;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated == true && User.IsInRole(nameof(UserRole.Admin)))
        {
            return RedirectToAction("Dashboard", "Admin");
        }

        var resources = await _db.Resources
            .AsNoTracking()
            .Include(r => r.UploadedByUser)
            .Include(r => r.Ratings)
            .Include(r => r.Bookmarks)
            .Where(r => r.Status == ResourceStatus.Approved)
            .ToListAsync();

        var trending = resources
            .Select(r =>
            {
                var totalWeight = r.Ratings.Sum(x => x.IsExpert ? 1.5 : 1.0);
                var avgRating = totalWeight > 0 ? r.Ratings.Sum(x => x.RatingValue * (x.IsExpert ? 1.5 : 1.0)) / totalWeight : 0;
                var bookmarks = r.Bookmarks.Count;
                var score = _recommendationService.CalculatePopularityScore(avgRating, bookmarks, r.Views);
                return new ResourceListItemViewModel
                {
                    ResourceId = r.ResourceId,
                    Title = r.Title,
                    Description = r.Description,
                    Subject = r.Subject,
                    Url = r.Url,
                    UploadedByName = r.UploadedByUser?.Name ?? "Unknown",
                    UploadedAt = r.UploadedAt,
                    Views = r.Views,
                    AverageRating = avgRating,
                    BookmarkCount = bookmarks,
                    PopularityScore = score,
                    Status = r.Status,
                    RejectionReason = r.RejectionReason,
                    PendingExpertReview = r.PendingExpertReview
                };
            })
            .OrderByDescending(r => r.PopularityScore)
            .Take(8)
            .ToList();

        return View(trending);
    }

    [Route("404-redirect")]
    [HttpGet]
    public IActionResult RedirectRole404()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole(nameof(UserRole.Admin))) return RedirectToAction("Dashboard", "Admin");
            if (User.IsInRole(nameof(UserRole.Expert))) return RedirectToAction("Dashboard", "Expert");
            if (User.IsInRole(nameof(UserRole.Student))) return RedirectToAction("Profile", "Account");
            
            // ExpertPending or Ghost -> Home
            return RedirectToAction("Index", "Home");
        }
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View();
    }
}

