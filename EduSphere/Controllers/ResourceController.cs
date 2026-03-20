using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Security;
using EduSphere.Services;
using EduSphere.ViewModels;

namespace EduSphere.Controllers;

public class ResourceController(
    ApplicationDbContext db,
    IRecommendationService recommendationService,
    INotificationService notificationService) : Controller
{
    private const string OtherSubjectOptionValue = "__other__";
    private const int DefaultResourcePageSize = 9;
    private const int MaxResourcePageSize = 24;

    private readonly ApplicationDbContext _db = db;
    private readonly IRecommendationService _recommendationService = recommendationService;
    private readonly INotificationService _notificationService = notificationService;

    [Authorize(AuthenticationSchemes = AuthSchemes.Student + "," + AuthSchemes.Admin)]
    [HttpGet]
    public async Task<IActionResult> Index(string? subject, string? q, int page = 1, int pageSize = DefaultResourcePageSize)
    {
        var normalizedSubject = string.IsNullOrWhiteSpace(subject) ? null : subject.Trim();
        var normalizedQuery = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 6, MaxResourcePageSize);
        var isExpert = User.IsInRole(nameof(UserRole.Expert));

        var query = _db.Resources
            .AsNoTracking()
            .Include(resource => resource.UploadedByUser)
            .Include(resource => resource.Ratings)
            .Include(resource => resource.Bookmarks)
            .Where(resource => resource.Status == ResourceStatus.Approved)
            .AsQueryable();

        // Hide pending expert review resources from non-expert users
        if (!isExpert)
        {
            query = query.Where(resource => !resource.PendingExpertReview);
        }

        if (normalizedSubject is not null)
        {
            query = query.Where(resource => resource.Subject == normalizedSubject);
        }

        if (normalizedQuery is not null)
        {
            query = query.Where(resource =>
                resource.Title.Contains(normalizedQuery) ||
                resource.Description.Contains(normalizedQuery) ||
                resource.Subject.Contains(normalizedQuery));
        }

        var rankedResources = (await query.ToListAsync())
            .Select(MapResourceListItem)
            .OrderByDescending(resource => resource.PopularityScore)
            .ThenByDescending(resource => resource.UploadedAt)
            .ToList();

        var totalItems = rankedResources.Count;
        var totalPages = totalItems == 0
            ? 1
            : (int)Math.Ceiling(totalItems / (double)safePageSize);
        safePage = Math.Min(safePage, totalPages);

        var resources = rankedResources
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToList();

        var subjects = await _db.Resources
            .AsNoTracking()
            .Where(resource => resource.Status == ResourceStatus.Approved)
            .Select(resource => resource.Subject)
            .Distinct()
            .OrderBy(subjectName => subjectName)
            .ToListAsync();

        var model = new ResourceIndexViewModel
        {
            Resources = resources,
            Subjects = subjects,
            SelectedSubject = normalizedSubject,
            Query = normalizedQuery,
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
    public async Task<IActionResult> Details(int id)
    {
        var resource = await _db.Resources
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
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        var isOwner = currentUserId.HasValue && resource.UploadedBy == currentUserId.Value;

        if (resource.Status != ResourceStatus.Approved && !isAdmin && !isOwner)
        {
            return NotFound();
        }

        resource.Views += 1;
        await _db.SaveChangesAsync();

        var totalWeight = resource.Ratings.Sum(r => r.IsExpert ? 1.5 : 1.0);
        var averageRating = totalWeight > 0 ? resource.Ratings.Sum(r => r.RatingValue * (r.IsExpert ? 1.5 : 1.0)) / totalWeight : 0;
        var bookmarkCount = resource.Bookmarks.Count;
        var popularityScore = _recommendationService.CalculatePopularityScore(averageRating, bookmarkCount, resource.Views);
        var relatedResources = await _recommendationService.GetRelatedAsync(id, resource.Subject);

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
            IsOwner = isOwner,
            IsAdmin = isAdmin,
            Comments = resource.Comments
                .OrderByDescending(comment => comment.CreatedAt)
                .Select(comment => new CommentDisplayViewModel
                {
                    CommentId = comment.CommentId,
                    UserId = comment.UserId,
                    UserName = comment.User?.Name ?? "Unknown",
                    CommentText = comment.CommentText,
                    CreatedAt = comment.CreatedAt,
                    CanDelete = currentUserId.HasValue &&
                        (comment.UserId == currentUserId.Value || isAdmin)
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
                    CanDelete = isAdmin
                })
                .ToList(),
            RelatedResources = relatedResources
        };

        return View(model);
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpGet]
    public async Task<IActionResult> Upload()
    {
        var model = new UploadResourceViewModel();
        await PopulateSubjectOptionsAsync(model.SelectedSubject);
        return View(model);
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(UploadResourceViewModel model)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            await PopulateSubjectOptionsAsync(model.SelectedSubject);
            return View(model);
        }

        var resolvedSubject = await ResolveAndPersistSubjectAsync(model.SelectedSubject, model.NewSubject);
        if (resolvedSubject is null)
        {
            await PopulateSubjectOptionsAsync(model.SelectedSubject);
            return View(model);
        }

        var resource = new Resource
        {
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            Subject = resolvedSubject,
            Url = model.Url.Trim(),
            UploadedBy = userId.Value,
            Status = ResourceStatus.Pending
        };

        resource.PendingExpertReview = await HasApprovedExpertForSubjectAsync(resource.Subject);

        _db.Resources.Add(resource);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Resource submitted successfully. It is pending admin approval.";
        return RedirectToAction(nameof(Details), new { id = resource.ResourceId });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var resource = await _db.Resources
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ResourceId == id);

        if (resource is null)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        if (!isAdmin && resource.UploadedBy != userId.Value)
        {
            return Forbid();
        }

        if (resource.Status == ResourceStatus.Approved)
        {
            TempData["Error"] = "Approved resources are locked and cannot be edited.";
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(new EditResourceViewModel
        {
            ResourceId = resource.ResourceId,
            Title = resource.Title,
            Description = resource.Description,
            Subject = resource.Subject,
            Url = resource.Url
        });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditResourceViewModel model)
    {
        if (id != model.ResourceId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var resource = await _db.Resources
            .FirstOrDefaultAsync(item => item.ResourceId == id);

        if (resource is null)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        if (!isAdmin && resource.UploadedBy != userId.Value)
        {
            return Forbid();
        }

        if (resource.Status == ResourceStatus.Approved)
        {
            ModelState.AddModelError(string.Empty, "Approved resources are locked and cannot be edited.");
            return View(model);
        }

        resource.Title = model.Title.Trim();
        resource.Description = model.Description.Trim();
        resource.Subject = model.Subject.Trim();
        resource.Url = model.Url.Trim();
        resource.Status = ResourceStatus.Pending;
        resource.RejectionReason = null;
        resource.PendingExpertReview = await HasApprovedExpertForSubjectAsync(resource.Subject);

        await EnsureSubjectExistsAsync(resource.Subject);

        await _db.SaveChangesAsync();

        TempData["Success"] = "Resource updated and resubmitted for approval.";
        return RedirectToAction(nameof(Details), new { id = resource.ResourceId });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Admin, Roles = nameof(UserRole.Admin))]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var resource = await _db.Resources
            .FirstOrDefaultAsync(item => item.ResourceId == id);

        if (resource is null)
        {
            return NotFound();
        }

        _db.Resources.Remove(resource);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Resource deleted.";
        return RedirectToAction("Resources", "Admin");
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpGet]
    public async Task<IActionResult> Bookmarks()
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var model = await _db.Bookmarks
            .AsNoTracking()
            .Where(bookmark =>
                bookmark.UserId == userId.Value &&
                bookmark.Resource != null &&
                bookmark.Resource.Status == ResourceStatus.Approved)
            .OrderByDescending(bookmark => bookmark.CreatedAt)
            .Select(bookmark => new ResourceListItemViewModel
            {
                ResourceId = bookmark.ResourceId,
                Title = bookmark.Resource!.Title,
                Description = bookmark.Resource.Description,
                Subject = bookmark.Resource.Subject,
                Url = bookmark.Resource.Url,
                UploadedByName = bookmark.Resource.UploadedByUser != null
                    ? bookmark.Resource.UploadedByUser.Name
                    : "Unknown",
                UploadedAt = bookmark.Resource.UploadedAt,
                Views = bookmark.Resource.Views,
                AverageRating = bookmark.Resource.Ratings
                    .Select(rating => (double?)rating.RatingValue)
                    .Average() ?? 0,
                BookmarkCount = bookmark.Resource.Bookmarks.Count,
                PopularityScore =
                    ((bookmark.Resource.Ratings.Select(rating => (double?)rating.RatingValue).Average() ?? 0) * 2) +
                    bookmark.Resource.Bookmarks.Count +
                    bookmark.Resource.Views,
                Status = bookmark.Resource.Status,
                RejectionReason = bookmark.Resource.RejectionReason,
                BookmarkedAt = bookmark.CreatedAt,
                PendingExpertReview = bookmark.Resource.PendingExpertReview
            })
            .ToListAsync();

        return View(model);
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rate(int resourceId, int ratingValue)
    {
        if (ratingValue is < 1 or > 5)
        {
            return RedirectToAction(nameof(Details), new { id = resourceId });
        }

        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var resource = await _db.Resources
            .FirstOrDefaultAsync(item => item.ResourceId == resourceId && item.Status == ResourceStatus.Approved);

        if (resource is null)
        {
            return NotFound();
        }

        var existing = await _db.Ratings
            .FirstOrDefaultAsync(rating => rating.UserId == userId.Value && rating.ResourceId == resourceId);

        var isExpert = User.IsInRole(nameof(UserRole.Expert));

        if (existing is null)
        {
            _db.Ratings.Add(new Rating
            {
                UserId = userId.Value,
                ResourceId = resourceId,
                RatingValue = ratingValue,
                IsExpert = isExpert
            });
        }
        else
        {
            existing.RatingValue = ratingValue;
            existing.IsExpert = isExpert;
        }

        if (isExpert)
        {
            resource.PendingExpertReview = false;
        }

        await _db.SaveChangesAsync();

        // Recalculate Score
        var allRatings = await _db.Ratings.Where(r => r.ResourceId == resourceId).ToListAsync();
        double totalWeight = 0;
        double weightedSum = 0;
        foreach (var r in allRatings)
        {
            double w = r.IsExpert ? 1.5 : 1.0;
            totalWeight += w;
            weightedSum += r.RatingValue * w;
        }
        resource.Score = totalWeight > 0 ? weightedSum / totalWeight : 0;
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(Details), new { id = resourceId });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleBookmark(int resourceId, string? returnUrl)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var resourceExists = await _db.Resources.AnyAsync(resource =>
            resource.ResourceId == resourceId && resource.Status == ResourceStatus.Approved);

        if (!resourceExists)
        {
            return NotFound();
        }

        var existing = await _db.Bookmarks
            .FirstOrDefaultAsync(bookmark => bookmark.UserId == userId.Value && bookmark.ResourceId == resourceId);

        if (existing is null)
        {
            _db.Bookmarks.Add(new Bookmark
            {
                UserId = userId.Value,
                ResourceId = resourceId
            });
        }
        else
        {
            _db.Bookmarks.Remove(existing);
        }

        await _db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Details), new { id = resourceId });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int resourceId, string commentText)
    {
        if (string.IsNullOrWhiteSpace(commentText))
        {
            TempData["Error"] = "Comment cannot be empty.";
            return RedirectToAction(nameof(Details), new { id = resourceId });
        }

        if (commentText.Trim().Length > 1000)
        {
            TempData["Error"] = "Comment cannot exceed 1000 characters.";
            return RedirectToAction(nameof(Details), new { id = resourceId });
        }

        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var resourceExists = await _db.Resources.AnyAsync(resource =>
            resource.ResourceId == resourceId && resource.Status == ResourceStatus.Approved);

        if (!resourceExists)
        {
            return NotFound();
        }

        _db.Comments.Add(new Comment
        {
            UserId = userId.Value,
            ResourceId = resourceId,
            CommentText = commentText.Trim()
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = "Comment posted successfully.";
        return RedirectToAction(nameof(Details), new { id = resourceId });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(int commentId)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var comment = await _db.Comments
            .FirstOrDefaultAsync(item => item.CommentId == commentId);

        if (comment is null)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        if (comment.UserId != userId.Value && !isAdmin)
        {
            return Forbid();
        }

        var resourceId = comment.ResourceId;
        _db.Comments.Remove(comment);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Comment deleted.";
        return RedirectToAction(nameof(Details), new { id = resourceId });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Report(int id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "A report reason is required.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var normalizedReason = reason.Trim();
        if (normalizedReason.Length > 300)
        {
            TempData["Error"] = "Report reason cannot exceed 300 characters.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var resource = await _db.Resources
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ResourceId == id && item.Status == ResourceStatus.Approved);

        if (resource is null)
        {
            return NotFound();
        }

        if (resource.UploadedBy == userId.Value)
        {
            return Forbid();
        }

        var existingReport = await _db.ResourceReports
            .AsNoTracking()
            .AnyAsync(report => report.ResourceId == id && report.ReportedByUserId == userId.Value);

        if (existingReport)
        {
            TempData["Error"] = "You have already reported this resource.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var isExpertReporter = User.IsInRole(nameof(UserRole.Expert));
        bool isSubjectExpert = false;
        
        if (isExpertReporter)
        {
            isSubjectExpert = await _db.ExpertSubjects
                .Include(es => es.Subject)
                .AnyAsync(es => es.UserId == userId.Value && es.Subject != null && es.Subject.Name == resource.Subject);
        }

        _db.ResourceReports.Add(new ResourceReport
        {
            ResourceId = id,
            ReportedByUserId = userId.Value,
            Reason = normalizedReason,
            Status = ReportStatus.Pending,
            IsResolved = false,
            IsExpertReport = isSubjectExpert
        });

        await _db.SaveChangesAsync();

        var reporterName = User.Identity?.Name ?? "Unknown";
        var resourceTitle = resource.Title;
        var admins = await _db.Users.Where(u => u.Role == UserRole.Admin).ToListAsync();
        
        foreach (var admin in admins)
        {
            if (isSubjectExpert) 
            {
                await _notificationService.CreateAsync(admin.UserId, $"EXPERT REPORT: Expert {reporterName} has reported resource '{resourceTitle}'. This report is mandatory - you must review and remove this resource.");
            }
            else
            {
                await _notificationService.CreateAsync(admin.UserId, $"New report submitted on resource '{resourceTitle}' by {reporterName}. Review required.");
            }
        }

        if (isExpertReporter && !isSubjectExpert)
        {
            TempData["Success"] = "Report submitted. Since this resource is outside your expert subject areas, it will be reviewed as a standard user report.";
        }
        else
        {
            TempData["Success"] = "Your report has been submitted. Admin will review it.";
        }
        
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task PopulateSubjectOptionsAsync(string? selectedSubject)
    {
        var subjects = await _db.Subjects
            .AsNoTracking()
            .OrderBy(subject => subject.Name)
            .Select(subject => subject.Name)
            .ToListAsync();

        ViewBag.Subjects = subjects;
        ViewBag.SelectedSubject = selectedSubject;
        ViewBag.OtherSubjectOptionValue = OtherSubjectOptionValue;
    }

    private async Task<string?> ResolveAndPersistSubjectAsync(string selectedSubject, string? newSubject)
    {
        var normalizedSelected = selectedSubject?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedSelected))
        {
            ModelState.AddModelError(nameof(UploadResourceViewModel.SelectedSubject), "Please select a subject.");
            return null;
        }

        var resolvedSubject = string.Equals(normalizedSelected, OtherSubjectOptionValue, StringComparison.Ordinal)
            ? newSubject?.Trim() ?? string.Empty
            : normalizedSelected;

        if (string.IsNullOrWhiteSpace(resolvedSubject))
        {
            ModelState.AddModelError(nameof(UploadResourceViewModel.NewSubject), "Please enter the new subject name.");
            return null;
        }

        if (resolvedSubject.Length > 100)
        {
            ModelState.AddModelError(nameof(UploadResourceViewModel.NewSubject), "Subject cannot exceed 100 characters.");
            return null;
        }

        await EnsureSubjectExistsAsync(resolvedSubject);
        return resolvedSubject;
    }

    private async Task EnsureSubjectExistsAsync(string subjectName)
    {
        var normalizedSubject = subjectName.Trim();
        if (string.IsNullOrWhiteSpace(normalizedSubject))
        {
            return;
        }

        var normalizedLower = normalizedSubject.ToLower();
        var exists = await _db.Subjects
            .AsNoTracking()
            .AnyAsync(subject => subject.Name.ToLower() == normalizedLower);

        if (exists)
        {
            return;
        }

        _db.Subjects.Add(new Subject { Name = normalizedSubject });
        await _db.SaveChangesAsync();
    }

    private Task<bool> HasApprovedExpertForSubjectAsync(string subjectName)
    {
        var normalizedSubject = subjectName.Trim();
        return _db.ExpertSubjects
            .AnyAsync(es =>
                es.Subject != null &&
                es.User != null &&
                es.Subject.Name == normalizedSubject &&
                es.User.Role == UserRole.Expert &&
                es.User.IsApprovedExpert &&
                es.User.IsActive);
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
}

