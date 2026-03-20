using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Security;
using EduSphere.Services;
using EduSphere.ViewModels;

namespace EduSphere.Controllers;

[Authorize(AuthenticationSchemes = AuthSchemes.Admin, Roles = nameof(UserRole.Admin))]
public class AdminController(
    ApplicationDbContext db,
    IRecommendationService recommendationService,
    INotificationService notificationService) : Controller
{
    private const int DefaultAdminResourcePageSize = 12;
    private const int MaxAdminResourcePageSize = 36;

    private readonly ApplicationDbContext _db = db;
    private readonly IRecommendationService _recommendationService = recommendationService;
    private readonly INotificationService _notificationService = notificationService;

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var todayUtc = DateTime.UtcNow.Date;

        var pendingResources = await _db.Resources
            .AsNoTracking()
            .Include(resource => resource.UploadedByUser)
            .Include(resource => resource.Ratings)
            .Include(resource => resource.Bookmarks)
            .Where(resource => resource.Status == ResourceStatus.Pending)
            .OrderByDescending(resource => resource.UploadedAt)
            .ToListAsync();

        var model = new AdminDashboardViewModel
        {
            TotalUsers = await _db.Users.CountAsync(),
            TotalResources = await _db.Resources.CountAsync(),
            PendingResources = pendingResources.Count,
            UnresolvedReports = await _db.ResourceReports.CountAsync(report => !report.IsResolved),
            OldestPending = pendingResources.Count == 0
                ? (DateTime?)null
                : pendingResources.Min(resource => resource.UploadedAt),
            SubmittedToday = pendingResources.Count(resource => resource.UploadedAt.ToUniversalTime() >= todayUtc),
            PendingItems = pendingResources
                .Select(MapResourceListItem)
                .ToList()
        };

        return View(model);
    }

    [HttpGet]
    public IActionResult ManageResources() => RedirectToAction(nameof(Dashboard));

    [HttpGet]
    public async Task<IActionResult> Resources(
        ResourceStatus? status,
        int? uploadedBy,
        int page = 1,
        int pageSize = DefaultAdminResourcePageSize)
    {
        var requestedStatus = status.GetValueOrDefault();
        var usesDefaultApprovedFilter = !status.HasValue || requestedStatus == ResourceStatus.Approved;
        var effectiveStatus = usesDefaultApprovedFilter
            ? ResourceStatus.Approved
            : requestedStatus;
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 6, MaxAdminResourcePageSize);

        var query = _db.Resources
            .AsNoTracking()
            .Include(resource => resource.UploadedByUser)
            .Include(resource => resource.Ratings)
            .Include(resource => resource.Bookmarks)
            .AsQueryable();

        query = query.Where(resource => resource.Status == effectiveStatus);

        if (uploadedBy.HasValue)
        {
            query = query.Where(resource => resource.UploadedBy == uploadedBy.Value);
        }

        var totalItems = await query.CountAsync();
        var totalPages = totalItems == 0
            ? 1
            : (int)Math.Ceiling(totalItems / (double)safePageSize);
        safePage = Math.Min(safePage, totalPages);

        var resources = await query
            .OrderByDescending(resource => resource.UploadedAt)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync();

        var uploaderName = uploadedBy.HasValue
            ? await _db.Users
                .AsNoTracking()
                .Where(user => user.UserId == uploadedBy.Value)
                .Select(user => user.Name)
                .FirstOrDefaultAsync()
            : null;

        var model = new AdminResourceListViewModel
        {
            Resources = resources
                .Select(MapResourceListItem)
                .ToList(),
            SelectedStatus = effectiveStatus,
            IsDefaultApprovedFilter = usesDefaultApprovedFilter,
            UploadedBy = uploadedBy,
            UploaderName = uploaderName,
            Pagination = new PaginationViewModel
            {
                PageNumber = safePage,
                PageSize = safePageSize,
                TotalItems = totalItems
            }
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Preview(int id)
    {
        var resource = await _db.Resources
            .AsNoTracking()
            .Include(item => item.UploadedByUser)
            .Include(item => item.Ratings)
            .ThenInclude(rating => rating.User)
            .Include(item => item.Bookmarks)
            .Include(item => item.Comments)
            .ThenInclude(comment => comment.User)
            .FirstOrDefaultAsync(item => item.ResourceId == id);

        if (resource is null)
        {
            return NotFound();
        }

        var currentUserId = User.GetUserId();
        var averageRating = resource.Ratings.Count == 0 ? 0 : resource.Ratings.Average(rating => rating.RatingValue);
        var bookmarkCount = resource.Bookmarks.Count;
        var popularityScore = _recommendationService.CalculatePopularityScore(averageRating, bookmarkCount, resource.Views);
        var relatedResources = resource.Status == ResourceStatus.Approved
            ? await _recommendationService.GetRelatedAsync(id, resource.Subject)
            : [];

        var model = new ResourceDetailsViewModel
        {
            Resource = resource,
            AverageRating = averageRating,
            BookmarkCount = bookmarkCount,
            IsBookmarked = currentUserId.HasValue && resource.Bookmarks.Any(bookmark => bookmark.UserId == currentUserId.Value),
            CurrentUserRating = currentUserId.HasValue
                ? resource.Ratings.FirstOrDefault(rating => rating.UserId == currentUserId.Value)?.RatingValue
                : null,
            PopularityScore = popularityScore,
            IsOwner = currentUserId.HasValue && resource.UploadedBy == currentUserId.Value,
            IsAdmin = true,
            Comments = resource.Comments
                .OrderByDescending(comment => comment.CreatedAt)
                .Select(comment => new CommentDisplayViewModel
                {
                    CommentId = comment.CommentId,
                    UserId = comment.UserId,
                    UserName = comment.User?.Name ?? "Unknown",
                    CommentText = comment.CommentText,
                    CreatedAt = comment.CreatedAt,
                    CanDelete = true
                })
                .ToList(),
            Ratings = resource.Ratings
                .OrderByDescending(rating => rating.RatingValue)
                .ThenBy(rating => rating.User != null ? rating.User.Name : string.Empty)
                .Select(rating => new RatingDisplayViewModel
                {
                    RatingId = rating.RatingId,
                    UserId = rating.UserId,
                    UserName = rating.User?.Name ?? "Unknown",
                    RatingValue = rating.RatingValue,
                    CanDelete = true
                })
                .ToList(),
            RelatedResources = relatedResources
        };

        return View("~/Views/Resource/Details.cshtml", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteResource(int id)
    {
        var resource = await _db.Resources
            .FirstOrDefaultAsync(item => item.ResourceId == id);

        if (resource is null)
        {
            return NotFound();
        }

        var bookmarkerCount = await DeleteResourceWithRelationsAsync(
            resource,
            $"Your resource '{resource.Title}' has been permanently deleted by an administrator.");

        TempData["Success"] = $"Resource and all related data deleted. {bookmarkerCount} bookmarker(s) notified.";
        return RedirectToAction(nameof(Resources));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(int commentId)
    {
        var comment = await _db.Comments
            .FirstOrDefaultAsync(item => item.CommentId == commentId);

        if (comment is null)
        {
            return NotFound();
        }

        var resourceId = comment.ResourceId;
        _db.Comments.Remove(comment);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Comment deleted.";
        return RedirectToAction(nameof(Preview), new { id = resourceId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRating(int ratingId)
    {
        var rating = await _db.Ratings
            .FirstOrDefaultAsync(item => item.RatingId == ratingId);

        if (rating is null)
        {
            return NotFound();
        }

        var resourceId = rating.ResourceId;
        _db.Ratings.Remove(rating);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Review deleted.";
        return RedirectToAction(nameof(Preview), new { id = resourceId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var resource = await _db.Resources.FirstOrDefaultAsync(item => item.ResourceId == id);
        if (resource is null)
        {
            return NotFound();
        }

        resource.Status = ResourceStatus.Approved;
        resource.RejectionReason = null;
        await _db.SaveChangesAsync();

        await _notificationService.CreateAsync(
            resource.UploadedBy,
            $"Your resource \"{resource.Title}\" has been approved!");

        TempData["Success"] = "Resource approved.";
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? rejectionReason)
    {
        var normalizedReason = NormalizeOptionalReason(rejectionReason, 500);
        if (normalizedReason is null && !string.IsNullOrWhiteSpace(rejectionReason))
        {
            TempData["Error"] = "Rejection reason cannot exceed 500 characters.";
            return RedirectToAction(nameof(Dashboard));
        }

        var resource = await _db.Resources.FirstOrDefaultAsync(item => item.ResourceId == id);
        if (resource is null)
        {
            return NotFound();
        }

        resource.Status = ResourceStatus.Rejected;
        resource.RejectionReason = normalizedReason;
        await _db.SaveChangesAsync();

        await _notificationService.CreateAsync(
            resource.UploadedBy,
            BuildRejectionNotification(resource.Title, normalizedReason));

        TempData["Success"] = "Resource rejected.";
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkApprove(List<int> ids)
    {
        if (ids.Count == 0)
        {
            TempData["Error"] = "Select at least one resource.";
            return RedirectToAction(nameof(Dashboard));
        }

        var resources = await _db.Resources
            .Where(resource =>
                ids.Contains(resource.ResourceId) &&
                resource.Status == ResourceStatus.Pending)
            .ToListAsync();

        if (resources.Count == 0)
        {
            TempData["Error"] = "No pending resources were selected.";
            return RedirectToAction(nameof(Dashboard));
        }

        foreach (var resource in resources)
        {
            resource.Status = ResourceStatus.Approved;
            resource.RejectionReason = null;
        }

        await _db.SaveChangesAsync();

        foreach (var resource in resources)
        {
            await _notificationService.CreateAsync(
                resource.UploadedBy,
                $"Your resource \"{resource.Title}\" has been approved!");
        }

        TempData["Success"] = $"{resources.Count} resource(s) approved.";
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkReject(List<int> ids, string? rejectionReason)
    {
        if (ids.Count == 0)
        {
            TempData["Error"] = "Select at least one resource.";
            return RedirectToAction(nameof(Dashboard));
        }

        var normalizedReason = NormalizeOptionalReason(rejectionReason, 500);
        if (normalizedReason is null && !string.IsNullOrWhiteSpace(rejectionReason))
        {
            TempData["Error"] = "Shared rejection reason cannot exceed 500 characters.";
            return RedirectToAction(nameof(Dashboard));
        }

        var resources = await _db.Resources
            .Where(resource =>
                ids.Contains(resource.ResourceId) &&
                resource.Status == ResourceStatus.Pending)
            .ToListAsync();

        if (resources.Count == 0)
        {
            TempData["Error"] = "No pending resources were selected.";
            return RedirectToAction(nameof(Dashboard));
        }

        foreach (var resource in resources)
        {
            resource.Status = ResourceStatus.Rejected;
            resource.RejectionReason = normalizedReason;
        }

        await _db.SaveChangesAsync();

        foreach (var resource in resources)
        {
            await _notificationService.CreateAsync(
                resource.UploadedBy,
                BuildRejectionNotification(resource.Title, normalizedReason));
        }

        TempData["Success"] = $"{resources.Count} resource(s) rejected.";
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpGet]
    public async Task<IActionResult> Reports()
    {
        var reports = await _db.ResourceReports
            .AsNoTracking()
            .Include(report => report.Resource)
            .Include(report => report.ReportedByUser)
            .Where(report => !report.IsResolved && report.Resource != null)
            .OrderByDescending(report => report.CreatedAt)
            .Select(report => new ResourceReportListItemViewModel
            {
                ReportId = report.ReportId,
                ResourceId = report.ResourceId,
                ResourceTitle = report.Resource != null ? report.Resource.Title : "Unknown",
                ReportedByName = report.ReportedByUser != null ? report.ReportedByUser.Name : "Unknown",
                Reason = report.Reason,
                CreatedAt = report.CreatedAt,
                IsExpertReport = report.IsExpertReport
            })
            .ToListAsync();

        return View(reports);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkReadAndGo(int notificationId)
    {
        var notification = await _db.Notifications.FirstOrDefaultAsync(n => n.NotificationId == notificationId);
        if (notification != null)
        {
            notification.IsRead = true;
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Reports));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveReport(int id)
    {
        var report = await _db.ResourceReports
            .Include(r => r.Resource)
            .Include(r => r.ReportedByUser)
            .FirstOrDefaultAsync(item => item.ReportId == id);

        if (report is null || report.Resource is null)
        {
            return NotFound();
        }

        var resource = report.Resource;
        resource.ApprovedReportCount += 1;
        var approvedReportCount = resource.ApprovedReportCount;

        var shouldIssueWarning = !resource.ReportWarningIssued && approvedReportCount > 1;
        var shouldDeleteResource = resource.ReportWarningIssued && approvedReportCount > 1;

        if (shouldDeleteResource)
        {
            await _notificationService.CreateAsync(
                report.ReportedByUserId,
                $"Your report on '{resource.Title}' was approved. The resource was deleted due to repeated confirmed reports.");

            await DeleteResourceWithRelationsAsync(
                resource,
                $"Your resource '{resource.Title}' was deleted by an administrator after repeated confirmed reports.");

            TempData["Success"] = "Report approved. Resource deleted after repeated confirmed reports.";
            return RedirectToAction(nameof(Reports));
        }

        report.Status = ReportStatus.Approved;
        report.IsResolved = true;

        await _notificationService.CreateAsync(
            report.ReportedByUserId,
            $"Your report on '{resource.Title}' was approved by admin.");

        if (shouldIssueWarning)
        {
            resource.ReportWarningIssued = true;
            await _notificationService.CreateAsync(
                resource.UploadedBy,
                $"Warning: Your resource '{resource.Title}' now has multiple confirmed reports. Another confirmed report will trigger deletion.");

            TempData["Success"] = "Report approved and warning issued to uploader.";
        }
        else
        {
            await _notificationService.CreateAsync(
                resource.UploadedBy,
                $"A report on your resource '{resource.Title}' was approved by admin.");

            TempData["Success"] = "Report approved.";
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Reports));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectReport(int id)
    {
        var report = await _db.ResourceReports
            .Include(r => r.Resource)
            .FirstOrDefaultAsync(item => item.ReportId == id);

        if (report is null || report.Resource is null)
        {
            return NotFound();
        }

        report.Status = ReportStatus.Rejected;
        report.IsResolved = true;
        await _notificationService.CreateAsync(
            report.ReportedByUserId,
            $"Your report on '{report.Resource.Title}' was reviewed and rejected by admin.");

        await _db.SaveChangesAsync();
        TempData["Success"] = "Report rejected.";
        return RedirectToAction(nameof(Reports));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExpertRemoveResource(int id)
    {
        var report = await _db.ResourceReports
            .Include(r => r.Resource)
            .FirstOrDefaultAsync(item => item.ReportId == id);

        if (report is null || report.Resource is null)
        {
            return NotFound();
        }

        var resource = report.Resource;
        var resourceTitle = resource.Title;

        await _notificationService.CreateAsync(
            report.ReportedByUserId,
            $"Your expert report on '{resourceTitle}' was approved and the resource was removed.");

        await DeleteResourceWithRelationsAsync(
            resource,
            $"Your resource '{resourceTitle}' was removed by an administrator after an expert report.");

        TempData["Success"] = "Expert report enforced and resource removed.";
        return RedirectToAction(nameof(Reports));
    }

    private async Task<int> DeleteResourceWithRelationsAsync(Resource resource, string uploaderNotification)
    {
        var resourceId = resource.ResourceId;
        var resourceTitle = resource.Title;
        var uploaderId = resource.UploadedBy;

        var bookmarks = await _db.Bookmarks
            .Where(bookmark => bookmark.ResourceId == resourceId)
            .ToListAsync();
        var bookmarkerUserIds = bookmarks.Select(bookmark => bookmark.UserId).Distinct().ToList();

        var comments = await _db.Comments
            .Where(comment => comment.ResourceId == resourceId)
            .ToListAsync();
        var ratings = await _db.Ratings
            .Where(rating => rating.ResourceId == resourceId)
            .ToListAsync();
        var reports = await _db.ResourceReports
            .Where(report => report.ResourceId == resourceId)
            .ToListAsync();

        if (comments.Count > 0)
        {
            _db.Comments.RemoveRange(comments);
        }

        if (ratings.Count > 0)
        {
            _db.Ratings.RemoveRange(ratings);
        }

        if (bookmarks.Count > 0)
        {
            _db.Bookmarks.RemoveRange(bookmarks);
        }

        if (reports.Count > 0)
        {
            _db.ResourceReports.RemoveRange(reports);
        }

        _db.Resources.Remove(resource);
        await _db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(uploaderNotification))
        {
            await _notificationService.CreateAsync(uploaderId, uploaderNotification);
        }

        foreach (var userId in bookmarkerUserIds)
        {
            await _notificationService.CreateAsync(
                userId,
                $"A resource you bookmarked ('{resourceTitle}') has been deleted by an administrator and removed from your bookmarks.");
        }

        return bookmarkerUserIds.Count;
    }

    [HttpGet]
    public async Task<IActionResult> Users()
    {
        var users = await _db.Users
            .AsNoTracking()
            .Include(user => user.UploadedResources)
            .OrderBy(user => user.Name)
            .ToListAsync();

        var model = new UserManagementViewModel
        {
            Users = users.Select(user => new UserManagementListItemViewModel
            {
                UserId = user.UserId,
                Name = user.Name,
                Email = user.Email,
                Role = user.Role,
                IsActive = user.IsActive,
                UploadedResourceCount = user.UploadedResources.Count,
                JoinDate = user.JoinedAt
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int userId)
    {
        var currentUserId = User.GetUserId();
        if (currentUserId == userId)
        {
            TempData["Error"] = "You cannot change your own active status.";
            return RedirectToAction(nameof(Users));
        }

        var user = await _db.Users.FirstOrDefaultAsync(item => item.UserId == userId);
        if (user is null)
        {
            return NotFound();
        }

        user.IsActive = !user.IsActive;
        await _db.SaveChangesAsync();

        TempData["Success"] = user.IsActive
            ? "User activated."
            : "User deactivated.";
        return RedirectToAction(nameof(Users));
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
            PopularityScore = _recommendationService.CalculatePopularityScore(averageRating, bookmarkCount, resource.Views),
            Status = resource.Status,
            RejectionReason = resource.RejectionReason,
            PendingExpertReview = resource.PendingExpertReview,
            IsExpertReviewed = resource.Ratings.Any(r => r.IsExpert)
        };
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

    [HttpGet]
    public async Task<IActionResult> Experts()
    {
        var pendingExperts = await _db.Users
            .Include(u => u.ExpertSubjects)
            .ThenInclude(es => es.Subject)
            .Where(u => u.Role == UserRole.ExpertPending)
            .OrderByDescending(u => u.UserId)
            .ToListAsync();

        var model = pendingExperts.Select(u => new ExpertApplicationViewModel
        {
            UserId = u.UserId,
            Name = u.Name,
            Email = u.Email,
            SubjectsAppliedFor = string.Join(", ", u.ExpertSubjects.Select(es => es.Subject?.Name ?? "")),
            CredentialDescription = u.CredentialDescription
        }).ToList();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveExpert(int userId)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId);
        if (user == null || user.Role != UserRole.ExpertPending) return NotFound();

        user.Role = UserRole.Expert;
        user.IsApprovedExpert = true;
        await _db.SaveChangesAsync();

        await _notificationService.CreateAsync(user.UserId, "Expert application approved! You can now access your expert dashboard and start reviewing resources.");

        // Flag resources in these subjects as pending_expert_review if not rated by an expert yet
        var expertSubjects = await _db.ExpertSubjects
            .Include(es => es.Subject)
            .Where(es => es.UserId == user.UserId)
            .Select(es => es.Subject != null ? es.Subject.Name : string.Empty)
            .ToListAsync();

        foreach(var subj in expertSubjects)
        {
            var unreviewedResourcesInSubj = await _db.Resources
                .Include(r => r.Ratings)
                .Where(r => r.Subject == subj && r.Status == ResourceStatus.Approved)
                .ToListAsync();

            foreach(var res in unreviewedResourcesInSubj)
            {
                if (!res.Ratings.Any(r => r.IsExpert))
                {
                    res.PendingExpertReview = true;
                }
            }
        }
        await _db.SaveChangesAsync();

        TempData["Success"] = "Expert application approved and resources flagged for review.";
        return RedirectToAction(nameof(Experts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectExpert(int userId)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId);
        if (user == null || user.Role != UserRole.ExpertPending) return NotFound();

        user.Role = UserRole.Student;
        user.IsApprovedExpert = false;
        await _db.SaveChangesAsync();

        await _notificationService.CreateAsync(
            user.UserId,
            "Expert application denied. Your account remains active as a student account.");

        TempData["Success"] = "Expert application rejected. User kept as student.";
        return RedirectToAction(nameof(Experts));
    }
}

