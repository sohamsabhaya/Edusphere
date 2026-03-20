using System.IO;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;
using EduSphere.Data;
using EduSphere.Hubs;
using EduSphere.Security;
using EduSphere.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services
    .AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services
    .AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(
        builder.Environment.ContentRootPath,
        ".data-protection-keys")));

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    var mysqlConnection = builder.Configuration.GetConnectionString("MySqlConnection")
        ?? throw new InvalidOperationException("Missing connection string 'ConnectionStrings:MySqlConnection'. Set it in appsettings.json or environment variables.");

    options.UseMySql(
        mysqlConnection,
        new MariaDbServerVersion(new Version(10, 4, 32)),
        mySqlOptions => mySqlOptions.EnableRetryOnFailure());
});

builder.Services
    .AddAuthentication(options =>
    {
        // Syllabus: use the built-in policy scheme so Student + Admin cookies can coexist per browser tab.
        options.DefaultScheme = AuthSchemes.App;
        options.DefaultChallengeScheme = AuthSchemes.Student;
    })
    .AddPolicyScheme(AuthSchemes.App, AuthSchemes.App, options =>
    {
        options.ForwardDefaultSelector = context =>
        {
            var path = context.Request.Path;
            if (path.StartsWithSegments("/Admin", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWithSegments("/api/admin", StringComparison.OrdinalIgnoreCase))
            {
                return AuthSchemes.Admin;
            }

            var hasStudent = context.Request.Cookies.ContainsKey(AuthSchemes.StudentCookieName);
            var hasAdmin = context.Request.Cookies.ContainsKey(AuthSchemes.AdminCookieName);

            if (hasAdmin && !hasStudent) 
            {
                return AuthSchemes.Admin;
            }
            
            return AuthSchemes.Student;
        };
    })
    .AddCookie(AuthSchemes.Student, options =>
    {
        options.Cookie.Name = AuthSchemes.StudentCookieName;
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var userIdValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var roleValue = context.Principal?.FindFirstValue(ClaimTypes.Role);

                if (!int.TryParse(userIdValue, out var userId))
                {
                    await RejectPrincipalAsync(context);
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var user = await db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(item => item.UserId == userId);

                if (user is null || !user.IsActive || !string.Equals(roleValue, user.Role.ToString(), StringComparison.Ordinal))
                {
                    await RejectPrincipalAsync(context);
                }
            }
        };
    })
    .AddCookie(AuthSchemes.Admin, options =>
    {
        options.Cookie.Name = AuthSchemes.AdminCookieName;
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var userIdValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var roleValue = context.Principal?.FindFirstValue(ClaimTypes.Role);

                if (!int.TryParse(userIdValue, out var userId))
                {
                    await RejectPrincipalAsync(context);
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var user = await db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(item => item.UserId == userId);

                if (user is null || !user.IsActive || !string.Equals(roleValue, user.Role.ToString(), StringComparison.Ordinal))
                {
                    await RejectPrincipalAsync(context);
                }
            }
        };
    });

builder.Services.AddSignalR();
builder.Services.AddAuthorization();
builder.Services.AddScoped<IRecommendationService, RecommendationService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddSingleton<IPasswordService, PasswordService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var startupLogger = scope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("Startup");

    if (db.Database.GetMigrations().Any())
    {
        db.Database.Migrate();
    }
    else
    {
        db.Database.EnsureCreated();
    }

    MySqlDateTimeSchemaRepair.EnsureDateTimeColumns(db, startupLogger);

    var seedDemoData = builder.Configuration.GetValue<bool>("SeedDemoData");
    if (seedDemoData)
    {
        DbInitializer.Seed(db);
        DbInitializer.RepairLegacyUserData(db);
    }
}

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

app.MapFallback(context =>
{
    context.Response.Redirect("/404-redirect");
    return Task.CompletedTask;
});

app.Run();

static async Task RejectPrincipalAsync(CookieValidatePrincipalContext context)
{
    context.RejectPrincipal();
    await context.HttpContext.SignOutAsync(context.Scheme.Name);
}
