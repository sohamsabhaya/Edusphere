using Microsoft.EntityFrameworkCore;
using EduSphere.Models;

namespace EduSphere.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<Rating> Ratings => Set<Rating>();
    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ResourceReport> ResourceReports => Set<ResourceReport>();

    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<ExpertSubject> ExpertSubjects => Set<ExpertSubject>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<User>()
            .Property(u => u.Role)
            .HasConversion<string>()
            .HasMaxLength(20);

        modelBuilder.Entity<Resource>()
            .Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(20);

        modelBuilder.Entity<Resource>()
            .Property(r => r.RejectionReason)
            .HasMaxLength(500);

        modelBuilder.Entity<Resource>()
            .HasOne(r => r.UploadedByUser)
            .WithMany(u => u.UploadedResources)
            .HasForeignKey(r => r.UploadedBy)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Rating>()
            .HasIndex(r => new { r.UserId, r.ResourceId })
            .IsUnique();

        modelBuilder.Entity<Bookmark>()
            .HasIndex(b => new { b.UserId, b.ResourceId })
            .IsUnique();

        modelBuilder.Entity<ResourceReport>()
            .HasIndex(r => new { r.ResourceId, r.ReportedByUserId })
            .IsUnique();

        modelBuilder.Entity<ExpertSubject>()
            .HasKey(es => new { es.UserId, es.SubjectId });

        modelBuilder.Entity<ExpertSubject>()
            .HasOne(es => es.User)
            .WithMany(u => u.ExpertSubjects)
            .HasForeignKey(es => es.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ExpertSubject>()
            .HasOne(es => es.Subject)
            .WithMany()
            .HasForeignKey(es => es.SubjectId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ResourceReport>()
            .Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(20);
    }
}

