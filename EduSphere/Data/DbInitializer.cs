using Microsoft.EntityFrameworkCore;
using EduSphere.Models;
using EduSphere.Services;

namespace EduSphere.Data;

public static class DbInitializer
{
    private const int MinimumResourcesPerSubject = 5;
    private const int MinimumUploadsPerUser = 3;

    private static readonly HashSet<string> LegacySeedEmails = new(StringComparer.OrdinalIgnoreCase)
    {
        "admin@edusphere.local",
        "student@edusphere.local"
    };

    private static readonly IReadOnlyList<string> SeedSubjects =
    [
        "Computer Networks",
        "Operating Systems",
        "Database Systems",
        "Data Structures and Algorithms",
        "Artificial Intelligence",
        "Machine Learning",
        "Software Engineering",
        "Cybersecurity",
        "Cloud Computing",
        "Discrete Mathematics"
    ];

    private static readonly IReadOnlyList<SeedUserDefinition> SeedUsers =
    [
        new("Jenil Vasoya", "jenil.vasoya.admin@edusphere.edu", "JenilVasoya@2026", UserRole.Admin, 180),
        new("Meet Akbari", "meet.akbari.student@edusphere.edu", "MeetAkbari@2026", UserRole.Student, 96),
        new("Divyang Gujarati", "divyang.gujarati.student@edusphere.edu", "DivyangGujarati@2026", UserRole.Student, 88),
        new("Pal Miyani", "pal.miyani.student@edusphere.edu", "PalMiyani@2026", UserRole.Student, 80),
        new("Namra Kevadiya", "namra.kevadiya.student@edusphere.edu", "NamraKevadiya@2026", UserRole.Student, 74),
        new("Raj Donga", "raj.donga.student@edusphere.edu", "RajDonga@2026", UserRole.Student, 68),
        new(
            "Dhruv Nasit",
            "dhruv.nasita.expert@edusphere.edu",
            "DhruvNasita@2026",
            UserRole.Expert,
            140,
            IsApprovedExpert: true,
            CredentialDescription: "AI and ML researcher supporting peer-reviewed academic projects."),
        new(
            "Fenil Ribadiya",
            "fenil.ribadiya.expert@edusphere.edu",
            "FenilRibadiya@2026",
            UserRole.Expert,
            132,
            IsApprovedExpert: true,
            CredentialDescription: "Software engineering mentor with database and cloud specialization."),
        new(
            "Smit Nakrani",
            "smit.nakrani.expert@edusphere.edu",
            "SmitNakrani@2026",
            UserRole.Expert,
            126,
            IsApprovedExpert: true,
            CredentialDescription: "Cybersecurity analyst focused on systems and network security.")
    ];

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> ExpertSubjectAssignments =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["dhruv.nasita.expert@edusphere.edu"] =
            [
                "Artificial Intelligence",
                "Machine Learning",
                "Data Structures and Algorithms",
                "Discrete Mathematics",
                "Database Systems",
                "Software Engineering",
                "Computer Networks"
            ],
            ["fenil.ribadiya.expert@edusphere.edu"] =
            [
                "Database Systems",
                "Software Engineering",
                "Cloud Computing",
                "Discrete Mathematics",
                "Operating Systems",
                "Cybersecurity",
                "Data Structures and Algorithms"
            ],
            ["smit.nakrani.expert@edusphere.edu"] =
            [
                "Cybersecurity",
                "Computer Networks",
                "Operating Systems",
                "Cloud Computing",
                "Artificial Intelligence",
                "Machine Learning"
            ]
        };

    private static readonly IReadOnlyDictionary<string, SubjectResourceBlueprint> SubjectResourceBlueprints =
        new Dictionary<string, SubjectResourceBlueprint>(StringComparer.OrdinalIgnoreCase)
        {
            ["Computer Networks"] = new(
                "https://gaia.cs.umass.edu/kurose_ross/",
                [
                    "Packet Switching and Delay Analysis",
                    "Subnetting Practice Workbook",
                    "Transport Layer Reliability Patterns",
                    "Routing Protocol Comparison Matrix",
                    "Wireshark Packet Trace Lab"
                ]),
            ["Operating Systems"] = new(
                "https://man7.org/linux/man-pages/",
                [
                    "CPU Scheduling Algorithm Drill",
                    "Deadlock Detection Case Study",
                    "Process Synchronization Notes",
                    "Virtual Memory Walkthrough",
                    "File System Allocation Strategies"
                ]),
            ["Database Systems"] = new(
                "https://use-the-index-luke.com/",
                [
                    "Relational Algebra Revision Set",
                    "Normalization from 1NF to BCNF",
                    "Transaction Isolation Scenarios",
                    "Index Design and Query Planning",
                    "SQL Join Optimization Patterns"
                ]),
            ["Data Structures and Algorithms"] = new(
                "https://cp-algorithms.com/",
                [
                    "Greedy vs Dynamic Programming Playbook",
                    "Graph Traversal and Shortest Path Notes",
                    "Tree Balancing and Rotation Patterns",
                    "Sliding Window and Two Pointer Patterns",
                    "Time Complexity Drill Pack"
                ]),
            ["Artificial Intelligence"] = new(
                "https://www.redblobgames.com/pathfinding/a-star/introduction.html",
                [
                    "Search Strategies and State Spaces",
                    "Knowledge Representation Quick Guide",
                    "Constraint Satisfaction Case Workbook",
                    "Heuristic Function Design Examples",
                    "AI Ethics and Bias Reflection Kit"
                ]),
            ["Machine Learning"] = new(
                "https://www.kaggle.com/learn/intro-to-machine-learning",
                [
                    "Feature Engineering Lab Notes",
                    "Regression and Classification Pipeline",
                    "Model Evaluation Metrics Handbook",
                    "Overfitting and Regularization Guide",
                    "Cross Validation Experiment Template"
                ]),
            ["Software Engineering"] = new(
                "https://www.atlassian.com/agile/scrum/sprint-planning",
                [
                    "Requirement Elicitation Checklist",
                    "Architecture Decision Record Toolkit",
                    "Agile Sprint Planning for Teams",
                    "Testing Pyramid Implementation Notes",
                    "Code Review and QA Workflow"
                ]),
            ["Cybersecurity"] = new(
                "https://owasp.org/www-project-web-security-testing-guide/",
                [
                    "Threat Modeling Practice Worksheet",
                    "Web Security Vulnerability Lab",
                    "Secure Coding Verification List",
                    "Incident Response Triage Plan",
                    "Identity and Access Control Patterns"
                ]),
            ["Cloud Computing"] = new(
                "https://kubernetes.io/docs/tutorials/kubernetes-basics/",
                [
                    "Containerization and Deployment Primer",
                    "Kubernetes Service Discovery Notes",
                    "Infrastructure as Code Starter Guide",
                    "Cloud Cost Optimization Checklist",
                    "Scalability and Fault Tolerance Lab"
                ]),
            ["Discrete Mathematics"] = new(
                "https://ocw.mit.edu/courses/18-062j-mathematics-for-computer-science-fall-2005/",
                [
                    "Logic and Proof Technique Workbook",
                    "Set Theory and Relations Drill",
                    "Combinatorics Problem Collection",
                    "Recurrence Relations Study Notes",
                    "Graph Theory Revision Capsule"
                ])
        };

    private static readonly IReadOnlyList<string> CommentTemplates =
    [
        "Clear structure for {0} and helpful for semester exam revision.",
        "The examples in this {0} resource are practical and easy to follow.",
        "Well-organized content that improved my understanding of {0}.",
        "This {0} material is concise and useful for quick recap sessions.",
        "Great balance of theory and practice for {0} study prep.",
        "Excellent breakdown of complex {0} concepts in simple terms.",
        "This resource helped me ace my {0} exam. Highly recommended!",
        "The diagrams and flowcharts make {0} so much easier to grasp.",
        "Perfect reference material for {0} assignments and projects.",
        "The step-by-step approach to {0} topics is phenomenal.",
        "Most comprehensive {0} study guide I've found so far.",
        "The practice problems at the end really solidified my {0} knowledge.",
        "Saved me hours of research for my {0} coursework.",
        "Finally, someone explained {0} in a way that makes sense!",
        "Bookmarking this for future {0} reference material."
    ];

    private static readonly IReadOnlyList<SeedResourceDefinition> SeedResources = BuildSeedResources();
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> ExpertEmailsBySubject = BuildExpertEmailsBySubject();

    public static void Seed(ApplicationDbContext db)
    {
        if (!ShouldRefreshSeedData(db))
        {
            return;
        }

        ValidateSeedConstraints(SeedResources);
        ResetSeedData(db);

        var passwordService = new PasswordService();
        var now = DateTime.UtcNow;

        var subjects = SeedSubjects
            .Select(name => new Subject { Name = name })
            .ToList();

        db.Subjects.AddRange(subjects);
        db.SaveChanges();

        var subjectByName = subjects.ToDictionary(subject => subject.Name, StringComparer.OrdinalIgnoreCase);

        var users = SeedUsers
            .Select(seed => new User
            {
                Name = seed.Name,
                Email = seed.Email,
                PasswordHash = passwordService.HashPassword(seed.Password),
                Role = seed.Role,
                IsActive = true,
                JoinedAt = now.AddDays(-seed.JoinedDaysAgo),
                IsApprovedExpert = seed.IsApprovedExpert,
                CredentialDescription = seed.CredentialDescription
            })
            .ToList();

        db.Users.AddRange(users);
        db.SaveChanges();

        var userByEmail = users.ToDictionary(user => user.Email, StringComparer.OrdinalIgnoreCase);
        var userEmailById = users.ToDictionary(user => user.UserId, user => user.Email);

        var expertSubjects = new List<ExpertSubject>();
        foreach (var assignment in ExpertSubjectAssignments)
        {
            if (!userByEmail.TryGetValue(assignment.Key, out var expert))
            {
                continue;
            }

            foreach (var subjectName in assignment.Value)
            {
                if (!subjectByName.TryGetValue(subjectName, out var subject))
                {
                    continue;
                }

                expertSubjects.Add(new ExpertSubject
                {
                    UserId = expert.UserId,
                    SubjectId = subject.SubjectId
                });
            }
        }

        db.ExpertSubjects.AddRange(expertSubjects);
        db.SaveChanges();

        var resources = SeedResources
            .Select(seed => new Resource
            {
                Title = seed.Title,
                Description = seed.Description,
                Subject = seed.Subject,
                Url = seed.Url,
                UploadedBy = userByEmail[seed.UploaderEmail].UserId,
                Status = seed.Status,
                Views = seed.Views,
                UploadedAt = now.AddDays(-seed.UploadedDaysAgo)
            })
            .ToList();

        db.Resources.AddRange(resources);
        db.SaveChanges();

        var ratings = BuildSeedRatings(resources, userByEmail, userEmailById);
        var bookmarks = BuildSeedBookmarks(resources, userByEmail, userEmailById, now);
        var comments = BuildSeedComments(resources, userByEmail, userEmailById, now);

        db.Ratings.AddRange(ratings);
        db.Bookmarks.AddRange(bookmarks);
        db.Comments.AddRange(comments);
        db.SaveChanges();

        UpdateResourceScoresAndReviewFlags(db);
    }

    public static void RepairLegacyUserData(ApplicationDbContext db)
    {
        var legacyUsers = db.Users
            .Where(user => user.JoinedAt == default)
            .ToList();

        if (legacyUsers.Count == 0)
        {
            return;
        }

        var repairedTimestamp = DateTime.UtcNow;

        foreach (var user in legacyUsers)
        {
            user.IsActive = true;
            user.JoinedAt = repairedTimestamp;
        }

        db.SaveChanges();
    }

    private static bool ShouldRefreshSeedData(ApplicationDbContext db)
    {
        if (!db.Users.Any())
        {
            return true;
        }

        var existingEmails = db.Users
            .AsNoTracking()
            .Select(user => user.Email)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (existingEmails.Overlaps(LegacySeedEmails))
        {
            return true;
        }

        var allSeedUsersPresent = SeedUsers.All(seed => existingEmails.Contains(seed.Email));
        if (!allSeedUsersPresent)
        {
            return true;
        }

        var seedEmails = SeedUsers.Select(seed => seed.Email).ToList();

        var existingSeedUsers = db.Users
            .AsNoTracking()
            .Where(user => seedEmails.Contains(user.Email))
            .Select(user => new { user.Email, user.Name })
            .ToList();

        var allSeedUserNamesMatch = SeedUsers.All(seed =>
            existingSeedUsers.Any(existing =>
                string.Equals(existing.Email, seed.Email, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(existing.Name, seed.Name, StringComparison.Ordinal)));

        if (!allSeedUserNamesMatch)
        {
            return true;
        }

        var existingSubjects = db.Subjects
            .AsNoTracking()
            .Select(subject => subject.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allSeedSubjectsPresent = SeedSubjects.All(existingSubjects.Contains);
        if (!allSeedSubjectsPresent)
        {
            return true;
        }

        var resourceCount = db.Resources.Count();
        return resourceCount < SeedResources.Count;
    }

    private static void ResetSeedData(ApplicationDbContext db)
    {
        db.ResourceReports.RemoveRange(db.ResourceReports);
        db.Comments.RemoveRange(db.Comments);
        db.Ratings.RemoveRange(db.Ratings);
        db.Bookmarks.RemoveRange(db.Bookmarks);
        db.Notifications.RemoveRange(db.Notifications);
        db.Resources.RemoveRange(db.Resources);
        db.ExpertSubjects.RemoveRange(db.ExpertSubjects);
        db.Users.RemoveRange(db.Users);
        db.Subjects.RemoveRange(db.Subjects);
        db.SaveChanges();
    }

    private static void UpdateResourceScoresAndReviewFlags(ApplicationDbContext db)
    {
        var subjectsWithApprovedExperts = db.ExpertSubjects
            .AsNoTracking()
            .Include(expertSubject => expertSubject.User)
            .Include(expertSubject => expertSubject.Subject)
            .Where(expertSubject =>
                expertSubject.User != null &&
                expertSubject.Subject != null &&
                expertSubject.User.Role == UserRole.Expert &&
                expertSubject.User.IsApprovedExpert &&
                expertSubject.User.IsActive)
            .Select(expertSubject => expertSubject.Subject!.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var resources = db.Resources
            .Include(resource => resource.Ratings)
            .ToList();

        foreach (var resource in resources)
        {
            var totalWeight = resource.Ratings.Sum(rating => rating.IsExpert ? 1.5 : 1.0);
            var weightedRatingSum = resource.Ratings.Sum(rating => rating.RatingValue * (rating.IsExpert ? 1.5 : 1.0));
            var weightedAverage = totalWeight > 0 ? weightedRatingSum / totalWeight : 0;

            resource.Score = weightedAverage;

            if (resource.Status == ResourceStatus.Approved && subjectsWithApprovedExperts.Contains(resource.Subject))
            {
                resource.PendingExpertReview = !resource.Ratings.Any(rating => rating.IsExpert);
            }
            else
            {
                resource.PendingExpertReview = false;
            }
        }

        db.SaveChanges();
    }

    private static IReadOnlyList<SeedResourceDefinition> BuildSeedResources()
    {
        var resources = new List<SeedResourceDefinition>(SeedSubjects.Count * MinimumResourcesPerSubject);
        var uploaderEmails = SeedUsers.Select(seed => seed.Email).ToArray();
        var uploadedDaysAgo = 220;

        for (var subjectIndex = 0; subjectIndex < SeedSubjects.Count; subjectIndex++)
        {
            var subject = SeedSubjects[subjectIndex];
            var blueprint = SubjectResourceBlueprints[subject];

            for (var resourceIndex = 0; resourceIndex < MinimumResourcesPerSubject; resourceIndex++)
            {
                var uploaderEmail = uploaderEmails[(subjectIndex + resourceIndex) % uploaderEmails.Length];
                var focusArea = blueprint.FocusAreas[resourceIndex];
                var views = 90 + (subjectIndex * 14) + (resourceIndex * 9);

                resources.Add(new SeedResourceDefinition(
                    Title: $"{subject}: {focusArea}",
                    Description: $"College-level revision material for {subject.ToLowerInvariant()} focused on {focusArea.ToLowerInvariant()} with worked examples and checkpoints.",
                    Subject: subject,
                    Url: blueprint.SourceUrl,
                    UploaderEmail: uploaderEmail,
                    Status: ResourceStatus.Approved,
                    Views: views,
                    UploadedDaysAgo: uploadedDaysAgo));

                uploadedDaysAgo -= 1;
            }
        }

        return resources;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> BuildExpertEmailsBySubject()
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var assignment in ExpertSubjectAssignments)
        {
            foreach (var subject in assignment.Value)
            {
                if (!map.TryGetValue(subject, out var expertEmails))
                {
                    expertEmails = new List<string>();
                    map[subject] = expertEmails;
                }

                expertEmails.Add(assignment.Key);
            }
        }

        return map.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)pair.Value,
            StringComparer.OrdinalIgnoreCase);
    }

    private static List<Rating> BuildSeedRatings(
        IReadOnlyList<Resource> resources,
        IReadOnlyDictionary<string, User> userByEmail,
        IReadOnlyDictionary<int, string> userEmailById)
    {
        var ratings = new List<Rating>(resources.Count * 2);
        var studentEmails = SeedUsers
            .Where(user => user.Role == UserRole.Student)
            .Select(user => user.Email)
            .ToList();
        var expertEmails = SeedUsers
            .Where(user => user.Role == UserRole.Expert)
            .Select(user => user.Email)
            .ToList();

        // Track expert reviews per subject (only 2 per subject)
        var expertReviewsBySubject = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < resources.Count; index++)
        {
            var resource = resources[index];
            var uploaderEmail = userEmailById[resource.UploadedBy];
            var subjectExpertEmails = ExpertEmailsBySubject.TryGetValue(resource.Subject, out var mappedExperts)
                ? mappedExperts
                : expertEmails;

            var excludedEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                uploaderEmail
            };

            var studentReviewerEmail = PickReviewer(studentEmails, excludedEmails, index + 2);

            // Only add expert review if limit not reached for this subject
            if (!expertReviewsBySubject.ContainsKey(resource.Subject))
            {
                expertReviewsBySubject[resource.Subject] = 0;
            }

            if (expertReviewsBySubject[resource.Subject] < 2)
            {
                var expertReviewerEmail = PickReviewer(subjectExpertEmails, excludedEmails, index);
                excludedEmails.Add(expertReviewerEmail);

                ratings.Add(new Rating
                {
                    ResourceId = resource.ResourceId,
                    UserId = userByEmail[expertReviewerEmail].UserId,
                    RatingValue = 4 + (index % 2),
                    IsExpert = true
                });

                expertReviewsBySubject[resource.Subject]++;
            }

            // Always add student review
            ratings.Add(new Rating
            {
                ResourceId = resource.ResourceId,
                UserId = userByEmail[studentReviewerEmail].UserId,
                RatingValue = 3 + (index % 3),
                IsExpert = false
            });
        }

        return ratings;
    }

    private static List<Bookmark> BuildSeedBookmarks(
        IReadOnlyList<Resource> resources,
        IReadOnlyDictionary<string, User> userByEmail,
        IReadOnlyDictionary<int, string> userEmailById,
        DateTime now)
    {
        var bookmarks = new List<Bookmark>(resources.Count);
        var bookmarkerEmails = SeedUsers
            .Where(user => user.Role != UserRole.Admin)
            .Select(user => user.Email)
            .ToList();

        for (var index = 0; index < resources.Count; index++)
        {
            var resource = resources[index];
            var uploaderEmail = userEmailById[resource.UploadedBy];
            var excludedEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                uploaderEmail
            };
            var bookmarkerEmail = PickReviewer(bookmarkerEmails, excludedEmails, index + 1);

            bookmarks.Add(new Bookmark
            {
                ResourceId = resource.ResourceId,
                UserId = userByEmail[bookmarkerEmail].UserId,
                CreatedAt = now.AddDays(-(index + 1))
            });
        }

        return bookmarks;
    }

    private static List<Comment> BuildSeedComments(
        IReadOnlyList<Resource> resources,
        IReadOnlyDictionary<string, User> userByEmail,
        IReadOnlyDictionary<int, string> userEmailById,
        DateTime now)
    {
        var comments = new List<Comment>();
        var commenterEmails = SeedUsers
            .Where(user => user.Role != UserRole.Admin)
            .Select(user => user.Email)
            .ToList();

        // Generate 2-3 comments per resource
        for (var index = 0; index < resources.Count; index++)
        {
            var resource = resources[index];
            var uploaderEmail = userEmailById[resource.UploadedBy];
            
            // Determine number of comments for this resource (2 or 3)
            var commentCount = 2 + (index % 2);
            
            for (var commentIdx = 0; commentIdx < commentCount; commentIdx++)
            {
                var excludedEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    uploaderEmail
                };
                
                var commenterEmail = PickReviewer(commenterEmails, excludedEmails, index + commentIdx + 3);
                var commentTemplate = CommentTemplates[(index + commentIdx) % CommentTemplates.Count];

                comments.Add(new Comment
                {
                    ResourceId = resource.ResourceId,
                    UserId = userByEmail[commenterEmail].UserId,
                    CommentText = string.Format(commentTemplate, resource.Subject.ToLowerInvariant()),
                    CreatedAt = now.AddDays(-(index + commentIdx + 1))
                });
            }
        }

        return comments;
    }

    private static string PickReviewer(IReadOnlyList<string> candidateEmails, HashSet<string> excludedEmails, int offset)
    {
        if (candidateEmails.Count == 0)
        {
            throw new InvalidOperationException("No candidate users are available for seed assignment.");
        }

        for (var i = 0; i < candidateEmails.Count; i++)
        {
            var candidate = candidateEmails[(offset + i) % candidateEmails.Count];
            if (!excludedEmails.Contains(candidate))
            {
                return candidate;
            }
        }

        return candidateEmails[offset % candidateEmails.Count];
    }

    private static void ValidateSeedConstraints(IReadOnlyList<SeedResourceDefinition> resources)
    {
        foreach (var subject in SeedSubjects)
        {
            var subjectResources = resources
                .Where(resource => string.Equals(resource.Subject, subject, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (subjectResources.Count < MinimumResourcesPerSubject)
            {
                throw new InvalidOperationException($"Seed data constraint failed: subject '{subject}' has fewer than {MinimumResourcesPerSubject} resources.");
            }

            var uniqueUploaders = subjectResources
                .Select(resource => resource.UploaderEmail)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            if (uniqueUploaders < MinimumResourcesPerSubject)
            {
                throw new InvalidOperationException($"Seed data constraint failed: subject '{subject}' does not have {MinimumResourcesPerSubject} unique uploaders.");
            }
        }

        var uploadsByEmail = resources
            .GroupBy(resource => resource.UploaderEmail, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

        var underAllocatedUsers = SeedUsers
            .Where(user => !uploadsByEmail.TryGetValue(user.Email, out var uploadCount) || uploadCount < MinimumUploadsPerUser)
            .Select(user => user.Email)
            .ToList();

        if (underAllocatedUsers.Count > 0)
        {
            throw new InvalidOperationException(
                $"Seed data constraint failed: these users have fewer than {MinimumUploadsPerUser} resources: {string.Join(", ", underAllocatedUsers)}.");
        }
    }

    private sealed record SeedUserDefinition(
        string Name,
        string Email,
        string Password,
        UserRole Role,
        int JoinedDaysAgo,
        bool IsApprovedExpert = false,
        string CredentialDescription = "");

    private sealed record SubjectResourceBlueprint(
        string SourceUrl,
        IReadOnlyList<string> FocusAreas);

    private sealed record SeedResourceDefinition(
        string Title,
        string Description,
        string Subject,
        string Url,
        string UploaderEmail,
        ResourceStatus Status,
        int Views,
        int UploadedDaysAgo);
}

