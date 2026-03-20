using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.ViewModels;

namespace EduSphere.Services;

public class RecommendationService(ApplicationDbContext db) : IRecommendationService
{
    private readonly ApplicationDbContext _db = db;

    public double CalculatePopularityScore(double averageRating, int bookmarks, int views)
        => (averageRating * 2) + bookmarks + views;

    public double CalculatePopularityScore(Resource resource)
    {
        var averageRating = resource.Ratings.Count == 0
            ? 0
            : resource.Ratings.Average(r => r.RatingValue);

        var bookmarkCount = resource.Bookmarks.Count;

        return CalculatePopularityScore(averageRating, bookmarkCount, resource.Views);
    }

    public async Task<List<ResourceListItemViewModel>> GetRelatedAsync(int resourceId, string subject, int count = 4)
    {
        var resources = await _db.Resources
            .AsNoTracking()
            .Include(r => r.UploadedByUser)
            .Include(r => r.Ratings)
            .Include(r => r.Bookmarks)
            .Where(r =>
                r.Status == ResourceStatus.Approved &&
                r.ResourceId != resourceId &&
                r.Subject == subject)
            .ToListAsync();

        return resources
            .Select(r =>
            {
                var averageRating = r.Ratings.Count == 0
                    ? 0
                    : r.Ratings.Average(rating => rating.RatingValue);
                var bookmarkCount = r.Bookmarks.Count;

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
                    AverageRating = averageRating,
                    BookmarkCount = bookmarkCount,
                    PopularityScore = CalculatePopularityScore(averageRating, bookmarkCount, r.Views),
                    Status = r.Status,
                    RejectionReason = r.RejectionReason
                };
            })
            .OrderByDescending(r => r.PopularityScore)
            .Take(count)
            .ToList();
    }
}

