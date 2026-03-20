using MySqlConnector;

// Utility script to patch database schema/metadata. Uses root (blank password) by default.
var connStr = Environment.GetEnvironmentVariable("DBFIX_CONNECTION") ??
              "Server=127.0.0.1;Port=3306;Database=edusphere;User=root;Password=;";
using var conn = new MySqlConnection(connStr);
await conn.OpenAsync();

async Task ExecSafe(string sql, string desc)
{
    try
    {
        using var c = conn.CreateCommand();
        c.CommandText = sql;
        await c.ExecuteNonQueryAsync();
        Console.WriteLine($"[OK]  {desc}");
    }
    catch (MySqlException ex) when (ex.Message.Contains("Duplicate column") || ex.Message.Contains("already exists"))
    {
        Console.WriteLine($"[SKIP] {desc} - already exists");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[ERR] {desc}: {ex.Message}");
    }
}

// Ensure target database exists and switch to it
await ExecSafe("CREATE DATABASE IF NOT EXISTS edusphere CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;", "Database edusphere");
await ExecSafe("USE edusphere;", "Switch to database");

// Create application DB user with permissions (for appsettings)
await ExecSafe("CREATE USER IF NOT EXISTS 'edusphere_user'@'localhost' IDENTIFIED BY 'StrongPassword123!';", "Create app user");
await ExecSafe("GRANT ALL PRIVILEGES ON edusphere.* TO 'edusphere_user'@'localhost';", "Grant privileges to app user");
await ExecSafe("FLUSH PRIVILEGES;", "Flush privileges");

// Users table new columns
await ExecSafe("ALTER TABLE Users ADD COLUMN WarningCount INT NOT NULL DEFAULT 0;", "Users.WarningCount");
await ExecSafe("ALTER TABLE Users ADD COLUMN IsDeactivated TINYINT(1) NOT NULL DEFAULT 0;", "Users.IsDeactivated");
await ExecSafe("ALTER TABLE Users ADD COLUMN UnderReviewCount INT NOT NULL DEFAULT 0;", "Users.UnderReviewCount");
await ExecSafe("ALTER TABLE Users ADD COLUMN IsApprovedExpert TINYINT(1) NOT NULL DEFAULT 0;", "Users.IsApprovedExpert");
await ExecSafe("ALTER TABLE Users ADD COLUMN CredentialDescription LONGTEXT CHARACTER SET utf8mb4 NOT NULL DEFAULT '';", "Users.CredentialDescription");

// Resources table new columns
await ExecSafe("ALTER TABLE Resources ADD COLUMN UnderReview TINYINT(1) NOT NULL DEFAULT 0;", "Resources.UnderReview");
await ExecSafe("ALTER TABLE Resources ADD COLUMN UnderReviewCount INT NOT NULL DEFAULT 0;", "Resources.UnderReviewCount");
await ExecSafe("ALTER TABLE Resources ADD COLUMN Score DOUBLE NOT NULL DEFAULT 0;", "Resources.Score");
await ExecSafe("ALTER TABLE Resources ADD COLUMN PendingExpertReview TINYINT(1) NOT NULL DEFAULT 0;", "Resources.PendingExpertReview");

// ResourceReports table new columns
await ExecSafe("ALTER TABLE ResourceReports ADD COLUMN Status VARCHAR(20) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'Pending';", "ResourceReports.Status");
await ExecSafe("ALTER TABLE ResourceReports ADD COLUMN IsExpertReport TINYINT(1) NOT NULL DEFAULT 0;", "ResourceReports.IsExpertReport");

// Ratings table new column
await ExecSafe("ALTER TABLE Ratings ADD COLUMN IsExpert TINYINT(1) NOT NULL DEFAULT 0;", "Ratings.IsExpert");

// Notifications table
await ExecSafe(@"CREATE TABLE IF NOT EXISTS Notifications (
    NotificationId INT NOT NULL AUTO_INCREMENT,
    UserId INT NOT NULL,
    Message VARCHAR(300) CHARACTER SET utf8mb4 NOT NULL,
    IsRead TINYINT(1) NOT NULL DEFAULT 0,
    CreatedAt DATETIME(6) NOT NULL,
    CONSTRAINT PK_Notifications PRIMARY KEY (NotificationId),
    CONSTRAINT FK_Notifications_Users_UserId FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;", "Notifications table");

await ExecSafe("CREATE INDEX IX_Notifications_UserId ON Notifications(UserId);", "IX_Notifications_UserId");

// Subjects table
await ExecSafe(@"CREATE TABLE IF NOT EXISTS Subjects (
    SubjectId INT NOT NULL AUTO_INCREMENT,
    Name VARCHAR(100) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT PK_Subjects PRIMARY KEY (SubjectId)
) CHARACTER SET=utf8mb4;", "Subjects table");

// ExpertSubjects table
await ExecSafe(@"CREATE TABLE IF NOT EXISTS ExpertSubjects (
    UserId INT NOT NULL,
    SubjectId INT NOT NULL,
    CONSTRAINT PK_ExpertSubjects PRIMARY KEY (UserId, SubjectId),
    CONSTRAINT FK_ExpertSubjects_Subjects_SubjectId FOREIGN KEY (SubjectId) REFERENCES Subjects(SubjectId) ON DELETE CASCADE,
    CONSTRAINT FK_ExpertSubjects_Users_UserId FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;", "ExpertSubjects table");

await ExecSafe("CREATE INDEX IX_ExpertSubjects_SubjectId ON ExpertSubjects(SubjectId);", "IX_ExpertSubjects_SubjectId");

// EF migration history table (mark initial migration as applied)
await ExecSafe(@"CREATE TABLE IF NOT EXISTS __EFMigrationsHistory (
    MigrationId varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    ProductVersion varchar(32) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT PK___EFMigrationsHistory PRIMARY KEY (MigrationId)
) CHARACTER SET=utf8mb4;", "__EFMigrationsHistory table");
await ExecSafe(@"INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES ('20260308121412_InitialCreate', '8.0.13');", "Seed __EFMigrationsHistory");

Console.WriteLine("\nAll done!");

