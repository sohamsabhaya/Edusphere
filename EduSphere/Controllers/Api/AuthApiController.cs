using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduSphere.Data;
using EduSphere.Models;
using EduSphere.Security;
using EduSphere.Services;
using EduSphere.ViewModels.Api;

namespace EduSphere.Controllers.Api;

[ApiController]
[Route("api/auth")]
public class AuthApiController(
    ApplicationDbContext db,
    IPasswordService passwordService) : ControllerBase
{
    private readonly ApplicationDbContext _db = db;
    private readonly IPasswordService _passwordService = passwordService;

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var emailExists = await _db.Users.AnyAsync(u => u.Email == normalizedEmail);
        if (emailExists)
        {
            return Conflict(new { message = "Email is already registered." });
        }

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = normalizedEmail,
            PasswordHash = _passwordService.HashPassword(request.Password),
            Role = UserRole.Student
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        await SignInUserAsync(user);

        return Ok(new
        {
            message = "Registration successful.",
            user = new { user.UserId, user.Name, user.Email, role = user.Role.ToString() }
        });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

        if (user is null || !_passwordService.VerifyPassword(request.Password, user.PasswordHash))
        {
            return Unauthorized(new { message = "Invalid email or password." });
        }

        if (!user.IsActive)
        {
            return Unauthorized(new { message = "Your account has been deactivated." });
        }

        await SignInUserAsync(user);

        return Ok(new
        {
            message = "Login successful.",
            user = new { user.UserId, user.Name, user.Email, role = user.Role.ToString() }
        });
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
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(claims, scheme));

        await HttpContext.SignInAsync(
            scheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
            });
    }
}

