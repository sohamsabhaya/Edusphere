using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduSphere.Data;

public static class MySqlDateTimeSchemaRepair
{
    private sealed record DateColumn(string TableName, string ColumnName);

    private static readonly IReadOnlyList<DateColumn> DateColumns =
    [
        new("Users", "JoinedAt"),
        new("Resources", "UploadedAt"),
        new("Bookmarks", "CreatedAt"),
        new("Comments", "CreatedAt"),
        new("Notifications", "CreatedAt"),
        new("ResourceReports", "CreatedAt")
    ];

    public static void EnsureDateTimeColumns(ApplicationDbContext db, ILogger logger)
    {
        var providerName = db.Database.ProviderName ?? string.Empty;
        if (!providerName.Contains("MySql", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            foreach (var dateColumn in DateColumns)
            {
                var dataType = GetColumnDataType(db, dateColumn);
                if (string.IsNullOrWhiteSpace(dataType))
                {
                    continue;
                }

                if (string.Equals(dataType, "datetime", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(dataType, "timestamp", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                logger.LogWarning(
                    "Repairing legacy date column {Table}.{Column} with source type {DataType}.",
                    dateColumn.TableName,
                    dateColumn.ColumnName,
                    dataType);

                NormalizeDateValues(db, dateColumn);
                AlterToDateTimeColumn(db, dateColumn);
            }
        }
        catch (DbException exception)
        {
            logger.LogWarning(
                exception,
                "Skipping MySQL date repair because schema metadata could not be queried.");
        }
    }

    private static string? GetColumnDataType(ApplicationDbContext db, DateColumn dateColumn)
    {
        var sql = $"""
SELECT DATA_TYPE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = '{dateColumn.TableName}'
  AND COLUMN_NAME = '{dateColumn.ColumnName}'
LIMIT 1;
""";

        return db.Database
            .SqlQueryRaw<string>(sql)
            .AsEnumerable()
            .FirstOrDefault();
    }

    private static void NormalizeDateValues(ApplicationDbContext db, DateColumn dateColumn)
    {
        var sql = $"""
UPDATE `{dateColumn.TableName}`
SET `{dateColumn.ColumnName}` = COALESCE(
    DATE_FORMAT(
        COALESCE(
            STR_TO_DATE(LEFT(REPLACE(`{dateColumn.ColumnName}`, 'T', ' '), 26), '%Y-%m-%d %H:%i:%s.%f'),
            STR_TO_DATE(LEFT(REPLACE(`{dateColumn.ColumnName}`, 'T', ' '), 19), '%Y-%m-%d %H:%i:%s')
        ),
        '%Y-%m-%d %H:%i:%s.%f'
    ),
    '1970-01-01 00:00:00.000000'
);
""";

        db.Database.ExecuteSqlRaw(sql);
    }

    private static void AlterToDateTimeColumn(ApplicationDbContext db, DateColumn dateColumn)
    {
        var sql = $"ALTER TABLE `{dateColumn.TableName}` MODIFY `{dateColumn.ColumnName}` DATETIME(6) NOT NULL;";
        db.Database.ExecuteSqlRaw(sql);
    }
}

