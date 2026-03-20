using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Security;
using EduSphere.Services;
using EduSphere.ViewModels;

namespace EduSphere.Controllers;

public class AccountController(
    ApplicationDbContext db,
    IPasswordService passwordService) : Controller
{
    private readonly ApplicationDbContext _db = db;
    private readonly IPasswordService _passwordService = passwordService;

    [HttpGet]
    public async Task<IActionResult> Register()
    {
        ViewBag.Subjects = await _db.Subjects.OrderBy(s => s.Name).ToListAsync();
        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Subjects = await _db.Subjects.OrderBy(s => s.Name).ToListAsync();
            return View(model);
        }

        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        var emailExists = await _db.Users.AnyAsync(u => u.Email == normalizedEmail);
        if (emailExists)
        {
            ModelState.AddModelError(nameof(model.Email), "Email is already registered.");
            ViewBag.Subjects = await _db.Subjects.OrderBy(s => s.Name).ToListAsync();
            return View(model);
        }
        
        var isApplyingForExpert = string.Equals(model.Role, "Expert", StringComparison.OrdinalIgnoreCase);

        if (isApplyingForExpert && (model.ExpertSubjects == null || model.ExpertSubjects.Count == 0))
        {
            ModelState.AddModelError(string.Empty, "At least one subject must be selected for expert registration.");
            ViewBag.Subjects = await _db.Subjects.OrderBy(s => s.Name).ToListAsync();
            return View(model);
        }

        var userRole = isApplyingForExpert ? UserRole.ExpertPending : UserRole.Student;

        var user = new User
        {
            Name = model.Name.Trim(),
            Email = normalizedEmail,
            PasswordHash = _passwordService.HashPassword(model.Password),
            Role = userRole,
            IsApprovedExpert = false,
            CredentialDescription = isApplyingForExpert ? model.CredentialDescription ?? string.Empty : string.Empty
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(); // save to get UserId

        var userInserted = await _db.Users
            .AsNoTracking()
            .AnyAsync(u => u.UserId == user.UserId);

        if (!userInserted)
        {
            ModelState.AddModelError(string.Empty, "Registration failed. Please try again.");
            ViewBag.Subjects = await _db.Subjects.OrderBy(s => s.Name).ToListAsync();
            return View(model);
        }

        if (isApplyingForExpert)
        {
            var subjects = await _db.Subjects.Where(s => model.ExpertSubjects.Contains(s.SubjectId)).ToListAsync();
            var subjectNames = string.Join(", ", subjects.Select(s => s.Name));
            
            foreach (var s in subjects) 
            {
                _db.ExpertSubjects.Add(new ExpertSubject
                {
                    UserId = user.UserId,
                    SubjectId = s.SubjectId
                });
            }
            await _db.SaveChangesAsync();

            var admins = await _db.Users.Where(u => u.Role == UserRole.Admin).ToListAsync();
            var notificationService = HttpContext.RequestServices.GetRequiredService<INotificationService>();
            foreach (var a in admins)
            {
                await notificationService.CreateAsync(a.UserId, $"New Expert Registration: {user.Name} has registered as an expert in: {subjectNames}. Please approve or reject their application.");
            }
            
            await SignInUserAsync(user);
            TempData["Success"] = "Your expert application has been submitted. You can browse the site while your application is under review. Some features will be unlocked after approval.";
            return RedirectToAction("Index", "Home");
        }

        await SignInUserAsync(user);
        TempData["Success"] = "Registration successful.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Login()
    {
        return View(new LoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

        if (user is null || !_passwordService.VerifyPassword(model.Password, user.PasswordHash))
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Your account is disabled.");
            return View(model);
        }

        if (user.IsDeactivated)
        {
            Response.StatusCode = 403;
            ModelState.AddModelError(string.Empty, "Your account has been deactivated. Contact admin.");
            return View(model);
        }

        await SignInUserAsync(user);

        if (user.Role == UserRole.Admin)
        {
            return RedirectToAction("Dashboard", "Admin");
        }

        return RedirectToAction("Index", "Home");
    }

    [Authorize(AuthenticationSchemes = AuthSchemes.Student)]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == userId.Value);

        if (user is null)
        {
            return NotFound();
        }

        var uploadedResources = await _db.Resources
            .AsNoTracking()
            .Include(resource => resource.Ratings)
            .Include(resource => resource.Bookmarks)
            .Where(resource => resource.UploadedBy == userId.Value)
            .OrderByDescending(resource => resource.UploadedAt)
            .ToListAsync();

        var bookmarkedResources = await _db.Bookmarks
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

        var ratings = await _db.Ratings
            .AsNoTracking()
            .Where(rating => rating.UserId == userId.Value)
            .ToListAsync();

        var model = new ProfileViewModel
        {
            UserId = user.UserId,
            Name = user.Name,
            Email = user.Email,
            Role = user.Role,
            UploadedResources = uploadedResources
                .Select(MapResourceListItem)
                .ToList(),
            BookmarkedResources = bookmarkedResources,
            TotalRatingsGiven = ratings.Count,
            AverageRatingGiven = ratings.Count == 0 ? 0 : ratings.Average(rating => rating.RatingValue)
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(string? scheme)
    {
        var resolvedScheme = string.Equals(scheme, AuthSchemes.Admin, StringComparison.Ordinal)
            ? AuthSchemes.Admin
            : string.Equals(scheme, AuthSchemes.Student, StringComparison.Ordinal)
                ? AuthSchemes.Student
                : User.IsInRole(nameof(UserRole.Admin))
                    ? AuthSchemes.Admin
                    : AuthSchemes.Student;

        await HttpContext.SignOutAsync(resolvedScheme);
        return RedirectToAction("Index", "Home");
    }

    private async Task SignInUserAsync(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        var scheme = user.Role == UserRole.Admin ? AuthSchemes.Admin : AuthSchemes.Student;
        var identity = new ClaimsIdentity(claims, scheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            scheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
            });
    }

    private static ResourceListItemViewModel MapResourceListItem(Resource resource)
    {
        var averageRating = resource.Ratings.Count == 0
            ? 0
            : resource.Ratings.Average(rating => rating.RatingValue);
        var bookmarkCount = resource.Bookmarks.Count;

        return new ResourceListItemViewModel
        {
            ResourceId = resource.ResourceId,
            Title = resource.Title,
            Description = resource.Description,
            Subject = resource.Subject,
            Url = resource.Url,
            UploadedByName = resource.UploadedByUser?.Name ?? "You",
            UploadedAt = resource.UploadedAt,
            Views = resource.Views,
            AverageRating = averageRating,
            BookmarkCount = bookmarkCount,
            PopularityScore = (averageRating * 2) + bookmarkCount + resource.Views,
            Status = resource.Status,
            RejectionReason = resource.RejectionReason,
            PendingExpertReview = resource.PendingExpertReview
        };
    }
}

