using Backend.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Backend.Tests;

public sealed class DatabaseBackupTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("unipro-backup-").FullName;
    private readonly TestClock clock = new();

    private string DatabasePath => Path.Combine(directory, "unipro.db");

    private string BackupDirectory => Path.Combine(directory, "backups");

    public DatabaseBackupTests() => clock.Set(2026, 12, 7);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void Backup_creates_independent_copy_including_wal_data()
    {
        using var writer = Open(DatabasePath);
        Execute(writer, "PRAGMA journal_mode = WAL; CREATE TABLE Notes (Text TEXT); INSERT INTO Notes VALUES ('zażółć')");

        var backup = Service().Backup("copy.db");

        Execute(writer, "DELETE FROM Notes");
        Assert.Equal(Path.Combine(BackupDirectory, "copy.db"), backup);
        using var copy = Open(backup!);
        Assert.Equal("zażółć", Scalar(copy, "SELECT Text FROM Notes"));
        Assert.Equal([backup!], Directory.GetFiles(BackupDirectory));
    }

    [Fact]
    public void Backup_uses_configured_directory_with_quote_in_name()
    {
        CreateDatabase();
        var custom = Path.Combine(directory, "kopie o'brien");

        var backup = Service(options: new() { Directory = custom }).Backup("copy.db");

        Assert.Equal(Path.Combine(custom, "copy.db"), backup);
        Assert.True(File.Exists(backup));
    }

    [Fact]
    public void Nothing_is_backed_up_when_disabled_in_memory_or_database_is_missing()
    {
        Assert.Null(Service().Backup("copy.db"));
        Assert.Null(Service("Data Source=:memory:").Backup("copy.db"));
        Service().RunDaily();
        CreateDatabase();
        Assert.Null(Service(options: new() { Enabled = false }).Backup("copy.db"));
        Service(options: new() { Enabled = false }).RunDaily();

        Assert.False(Directory.Exists(BackupDirectory));
        Assert.False(File.Exists(Path.Combine(directory, "copy.db")));
    }

    [Fact]
    public void Daily_backup_is_created_once_per_warsaw_day()
    {
        CreateDatabase();
        var today = Path.Combine(BackupDirectory, "unipro-daily-2026-12-07.db");

        Service().RunDaily();
        var created = File.GetLastWriteTimeUtc(today);
        using (var writer = Open(DatabasePath))
        {
            Execute(writer, "CREATE TABLE Later (Id INTEGER)");
        }

        Service().RunDaily();

        Assert.Equal([today], Directory.GetFiles(BackupDirectory));
        Assert.Equal(created, File.GetLastWriteTimeUtc(today));
    }

    [Fact]
    public void Daily_cleanup_keeps_recent_first_of_month_and_pre_migration_files()
    {
        CreateDatabase();
        Directory.CreateDirectory(BackupDirectory);
        string[] existing =
        [
            "unipro-daily-2026-09-15.db",
            "unipro-daily-2026-09-16.db",
            "unipro-daily-2026-10-01.db",
            "unipro-daily-2026-10-31.db",
            "unipro-daily-2026-11-02.db",
            "unipro-daily-2026-11-06.db",
            "unipro-daily-2026-11-07.db",
            "unipro-daily-reczna.db",
            "pre-migration-20260101-120000-AddOrders.db"
        ];
        foreach (var name in existing)
        {
            File.WriteAllText(Path.Combine(BackupDirectory, name), "");
        }

        Service().RunDaily();

        Assert.Equal(
            [
                "pre-migration-20260101-120000-AddOrders.db",
                "unipro-daily-2026-09-15.db",
                "unipro-daily-2026-10-01.db",
                "unipro-daily-2026-11-02.db",
                "unipro-daily-2026-11-07.db",
                "unipro-daily-2026-12-07.db",
                "unipro-daily-reczna.db"
            ],
            Directory.GetFiles(BackupDirectory).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Snapshot_is_taken_before_migrating_existing_database()
    {
        await using var db = Context();
        await db.GetService<IMigrator>().MigrateAsync("AddOrderShipping");

        var snapshot = await Service().BackupBeforeMigrationAsync(db);
        await db.Database.MigrateAsync();

        Assert.Equal("pre-migration-20261207-130000-SplitPodestSides.db", Path.GetFileName(snapshot));
        using var copy = Open(snapshot!);
        Assert.Equal(26L, Scalar(copy, "SELECT COUNT(*) FROM CuttingParts"));
        Assert.Equal(28, await db.CuttingParts.CountAsync());
        Assert.Null(await Service().BackupBeforeMigrationAsync(db));
    }

    [Fact]
    public async Task Snapshot_is_skipped_for_new_database()
    {
        await using var db = Context();

        Assert.Null(await Service().BackupBeforeMigrationAsync(db));
        await db.Database.MigrateAsync();

        Assert.False(Directory.Exists(BackupDirectory));
    }

    [Fact]
    public async Task Application_start_snapshots_database_before_migrating()
    {
        await using (var db = Context())
        {
            await db.GetService<IMigrator>().MigrateAsync("AddOrderShipping");
        }

        await using var app = Application();
        using var client = app.CreateClient();

        Assert.Single(Directory.GetFiles(BackupDirectory, "pre-migration-*-SplitPodestSides.db"));
    }

    [Fact]
    public async Task Application_does_not_migrate_when_snapshot_fails()
    {
        await using var db = Context();
        await db.GetService<IMigrator>().MigrateAsync("AddOrderShipping");
        File.WriteAllText(BackupDirectory, "plik w miejscu katalogu");

        await using var app = Application();

        Assert.ThrowsAny<IOException>(() => app.CreateClient());
        Assert.Contains("20261201090000_SplitPodestSides", await db.Database.GetPendingMigrationsAsync());
    }

    private WebApplicationFactory<Program> Application() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={DatabasePath}"));

    private SqliteBackupService Service(string? connectionString = null, DatabaseBackupOptions? options = null) => new(
        new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:Default", connectionString ?? $"Data Source={DatabasePath}")])
            .Build(),
        Options.Create(options ?? new()),
        clock,
        NullLogger<SqliteBackupService>.Instance);

    private AppDbContext Context() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={DatabasePath}").Options);

    private void CreateDatabase()
    {
        using var connection = Open(DatabasePath);
        Execute(connection, "CREATE TABLE Notes (Text TEXT)");
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        return connection;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
