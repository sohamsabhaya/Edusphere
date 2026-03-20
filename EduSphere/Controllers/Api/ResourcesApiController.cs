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
[Route("api/resources")]
public class ResourcesApiController(
    ApplicationDbContext db,
    IRecommendationService recommendationService) : ControllerBase
{
    private readonly ApplicationDbContext _db = db;
    private readonly IRecommendationService _recommendationService = recommendationService;

    [HttpGet]
    public async Task<IActionResult> GetResources()
    {
        var resources = await _db.Resources
            .AsNoTracking()
            .Include(resource => resource.UploadedByUser)
            .Include(resource => resource.Ratings)
            .Include(resource => resource.Bookmarks)
            .Where(resource => resource.Status == ResourceStatus.Approved)
            .ToListAsync();

        var ranked = resources
            .Select(BuildResourceResponse)
            .OrderByDescending(resource => resource.Score);

        return Ok(ranked);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetResource(int id)
    {
        var resource = await _db.Resources
            .AsNoTracking()
            .Include(item => item.UploadedByUser)
            .Include(item => item.Ratings)
            .Include(item => item.Bookmarks)
            .FirstOrDefaultAsync(item => item.ResourceId == id);

        if (resource is null)
        {
            return NotFound(new { message = "Resource not found." });
        }

        var currentUserId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        var isOwner = currentUserId.HasValue && resource.UploadedBy == currentUserId.Value;

        if (resource.Status != ResourceStatus.Approved && !isAdmin && !isOwner)
        {
            return NotFound(new { message = "Resource not found." });
        }

        return Ok(BuildResourceResponse(resource));
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost]
    public async Task<IActionResult> CreateResource(CreateResourceRequest request)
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

        var resource = new Resource
        {
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Subject = request.Subject.Trim(),
            Url = request.Url.Trim(),
            UploadedBy = userId.Value,
            Status = ResourceStatus.Pending
        };

        await EnsureSubjectExistsAsync(resource.Subject);
        resource.PendingExpertReview = await HasApprovedExpertForSubjectAsync(resource.Subject);

        _db.Resources.Add(resource);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetResource), new { id = resource.ResourceId }, new
        {
            message = "Resource created and pending approval.",
            resourceId = resource.ResourceId
        });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateResource(int id, EditResourceRequest request)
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

        var resource = await _db.Resources.FirstOrDefaultAsync(item => item.ResourceId == id);
        if (resource is null)
        {
            return NotFound(new { message = "Resource not found." });
        }

        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        if (!isAdmin && resource.UploadedBy != userId.Value)
        {
            return Forbid();
        }

        if (resource.Status == ResourceStatus.Approved)
        {
            return Conflict(new { message = "Approved resources are locked and cannot be edited." });
        }

        resource.Title = request.Title.Trim();
        resource.Description = request.Description.Trim();
        resource.Subject = request.Subject.Trim();
        resource.Url = request.Url.Trim();
        resource.Status = ResourceStatus.Pending;
        resource.RejectionReason = null;
        resource.PendingExpertReview = await HasApprovedExpertForSubjectAsync(resource.Subject);

        await EnsureSubjectExistsAsync(resource.Subject);

        await _db.SaveChangesAsync();

        var updatedResource = await _db.Resources
            .AsNoTracking()
            .Include(item => item.UploadedByUser)
            .Include(item => item.Ratings)
            .Include(item => item.Bookmarks)
            .FirstAsync(item => item.ResourceId == id);

        return Ok(new
        {
            message = "Resource updated and resubmitted for approval.",
            resource = BuildResourceResponse(updatedResource)
        });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpPost("{id:int}/report")]
    public async Task<IActionResult> ReportResource(int id, CreateResourceReportRequest request)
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

        var resource = await _db.Resources
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ResourceId == id && item.Status == ResourceStatus.Approved);

        if (resource is null)
        {
            return NotFound(new { message = "Resource not found." });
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
            return Conflict(new { message = "You have already reported this resource." });
        }

        var report = new ResourceReport
        {
            ResourceId = id,
            ReportedByUserId = userId.Value,
            Reason = request.Reason.Trim()
        };

        _db.ResourceReports.Add(report);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, new
        {
            message = "Report submitted.",
            reportId = report.ReportId
        });
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Admin, Roles = nameof(UserRole.Admin))]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteResource(int id)
    {
        var resource = await _db.Resources.FindAsync(id);
        if (resource is null)
        {
            return NotFound(new { message = "Resource not found." });
        }

        _db.Resources.Remove(resource);
        await _db.SaveChangesAsync();
        return NoContent();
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

    private dynamic BuildResourceResponse(Resource resource)
    {
        var averageRating = resource.Ratings.Count == 0 ? 0 : resource.Ratings.Average(rating => rating.RatingValue);
        var bookmarkCount = resource.Bookmarks.Count;

        return new
        {
            resource.ResourceId,
            resource.Title,
            resource.Description,
            resource.Subject,
            resource.Url,
            uploadedBy = resource.UploadedByUser?.Name ?? "Unknown",
            resource.Views,
            status = resource.Status,
            resource.RejectionReason,
            averageRating,
            bookmarks = bookmarkCount,
            score = _recommendationService.CalculatePopularityScore(averageRating, bookmarkCount, resource.Views),
            resource.UploadedAt
        };
    }
}

