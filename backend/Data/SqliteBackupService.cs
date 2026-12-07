using System.Globalization;
using Backend.Orders;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Backend.Data;

public class DatabaseBackupOptions
{
    public bool Enabled { get; set; } = true;
    public string? Directory { get; set; }
    public int DailyRetentionDays { get; set; } = 30;
}

public class SqliteBackupService(
    IConfiguration configuration,
    IOptions<DatabaseBackupOptions> options,
    TimeProvider clock,
    ILogger<SqliteBackupService> logger)
{
    private const string DailyPrefix = "unipro-daily-";

    private readonly string? databasePath = FilePath(configuration.GetConnectionString("Default"));

    public static string? FilePath(string? connectionString)
    {
        var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;
        return string.IsNullOrWhiteSpace(dataSource) || dataSource == ":memory:" || dataSource.StartsWith("file:")
            ? null
            : Path.GetFullPath(dataSource);
    }

    private bool CanBackup => options.Value.Enabled && File.Exists(databasePath);

    private string BackupDirectory => string.IsNullOrWhiteSpace(options.Value.Directory)
        ? Path.Combine(Path.GetDirectoryName(databasePath)!, "backups")
        : Path.GetFullPath(options.Value.Directory);

    public string? Backup(string fileName)
    {
        if (!CanBackup)
        {
            return null;
        }

        Directory.CreateDirectory(BackupDirectory);
        var target = Path.Combine(BackupDirectory, fileName);
        var temporary = target + ".tmp";
        File.Delete(temporary);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString();

        using (var connection = new SqliteConnection(connectionString))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "VACUUM INTO $target";
            command.Parameters.AddWithValue("$target", temporary);
            command.ExecuteNonQuery();
        }

        File.Move(temporary, target, overwrite: true);
        logger.LogInformation("Utworzono kopię bazy: {Path}", target);
        return target;
    }

    public async Task<string?> BackupBeforeMigrationAsync(AppDbContext db)
    {
        if (!File.Exists(databasePath))
        {
            return null;
        }

        string[] pending = [.. await db.Database.GetPendingMigrationsAsync()];
        if (pending.Length == 0)
        {
            return null;
        }

        var timestamp = MonthBoundary.Now(clock).ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var name = pending[0][(pending[0].IndexOf('_') + 1)..];
        var snapshot = Backup($"pre-migration-{timestamp}-{name}.db");
        logger.LogInformation(
            "Wdrażane migracje: {Migrations}. Snapshot przed migracją: {Snapshot}",
            string.Join(", ", pending),
            snapshot ?? "wyłączony w konfiguracji");
        return snapshot;
    }

    public void RunDaily()
    {
        if (!CanBackup)
        {
            return;
        }

        var today = DateOnly.FromDateTime(MonthBoundary.Now(clock));
        var fileName = $"{DailyPrefix}{today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.db";
        if (!File.Exists(Path.Combine(BackupDirectory, fileName)))
        {
            Backup(fileName);
        }

        DeleteExpired(today);
    }

    private void DeleteExpired(DateOnly today)
    {
        var oldestKept = today.AddDays(-options.Value.DailyRetentionDays);
        var expired = Directory.EnumerateFiles(BackupDirectory, $"{DailyPrefix}*.db")
            .Select(path => (Path: path, Date: DailyDate(path)))
            .Where(file => file.Date is not null)
            .GroupBy(file => (file.Date!.Value.Year, file.Date.Value.Month))
            .SelectMany(month => month.OrderBy(file => file.Date).Skip(1))
            .Where(file => file.Date < oldestKept)
            .ToList();

        foreach (var file in expired)
        {
            File.Delete(file.Path);
            logger.LogInformation("Usunięto starą kopię dzienną: {Path}", file.Path);
        }
    }

    private static DateOnly? DailyDate(string path) =>
        DateOnly.TryParseExact(
            Path.GetFileNameWithoutExtension(path)[DailyPrefix.Length..],
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date)
            ? date
            : null;
}
