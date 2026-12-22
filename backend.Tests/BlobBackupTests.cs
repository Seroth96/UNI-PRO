using System.IO.Compression;
using System.Text.Json;
using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Backend.Tests;

public sealed class BlobBackupTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly FakeStore store = new();
    private readonly TestClock clock = new();
    private readonly ServiceProvider services;
    private int scopesWithDatabase;

    public BlobBackupTests()
    {
        connection.Open();
        clock.Set(2026, 12, 8);
        ServiceCollection collection = [];
        collection.AddScoped(_ =>
        {
            scopesWithDatabase++;
            return Context();
        });
        services = collection.BuildServiceProvider();
    }

    public void Dispose()
    {
        services.Dispose();
        connection.Dispose();
    }

    [Fact]
    public async Task Export_contains_every_table_including_removed_rows_and_number_history()
    {
        await using var db = Context();
        await db.Database.MigrateAsync();
        var removedAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var order = new Order
        {
            ModelOrService = "Wentylator „Ł”",
            Company = "KLIENT-A",
            FanTypeId = 1,
            MaterialId = 1,
            Quantity = 2,
            Deadline = new DateOnly(2026, 12, 15),
            ProductionMonth = "2026-11",
            NumberedMonth = "2026-12",
            RemovedAt = removedAt,
            NumberHistory = [new() { Month = "2026-11", Number = 3 }],
            Stages = [new() { ProductionStageId = 1 }],
            CuttingParts = [new() { CuttingPartId = 1 }],
            UnitStages = [new() { UnitNumber = 1, ProductionStageId = 1, RemovedAt = removedAt }],
            UnitCuttingParts = [new() { UnitNumber = 1, CuttingPartId = 1 }],
            UnitShippings = [new() { UnitNumber = 1, ReadyToShipAt = removedAt }],
        };
        db.Orders.Add(order);
        db.Employees.Add(new Employee
        {
            FirstName = "Zofia",
            LastName = "Żak",
            RemovedAt = removedAt,
            Entries = [new() { Date = new DateOnly(2026, 12, 1), StartTime = new TimeOnly(7, 0), Hours = 8.25m }],
            Rates = [new() { EffectiveFrom = new DateOnly(2026, 12, 1), HourlyRate = 12.34m, HourlyBonusRate = 2m, RemovedAt = removedAt }],
        });
        await db.SaveChangesAsync();

        var tables = Tables(await DatabaseExporter.ExportAsync(db, clock.GetUtcNow(), CancellationToken.None));

        foreach (var type in db.Model.GetEntityTypes())
        {
            var table = tables.GetProperty(type.GetTableName()!);
            Assert.NotEqual(0, table.GetArrayLength());
            Assert.Equal(
                type.GetProperties().Select(x => x.GetColumnName()).Order(),
                table[0].EnumerateObject().Select(x => x.Name).Order());
        }

        Assert.Equal(db.Model.GetEntityTypes().Count() + 1, tables.EnumerateObject().Count(x => x.Name != "__EFMigrationsLock"));
        Assert.NotEqual(JsonValueKind.Null, tables.GetProperty("Orders")[0].GetProperty("RemovedAt").ValueKind);
        Assert.Equal("Wentylator „Ł”", tables.GetProperty("Orders")[0].GetProperty("ModelOrService").GetString());
        Assert.Equal(3, tables.GetProperty("OrderNumberHistory")[0].GetProperty("Number").GetInt32());
        Assert.Equal(28, tables.GetProperty("CuttingParts").GetArrayLength());
    }

    [Fact]
    public void SqlServer_values_keep_their_meaning_in_json()
    {
        Assert.Equal("2026-12-08", DatabaseExporter.JsonValue(new DateTime(2026, 12, 8), "date"));
        Assert.Equal("07:05:00", DatabaseExporter.JsonValue(new TimeSpan(7, 5, 0), "time"));
        Assert.Equal("\"2026-12-08T07:05:00Z\"", JsonSerializer.Serialize(DatabaseExporter.JsonValue(new DateTime(2026, 12, 8, 7, 5, 0), "datetime2")));
        Assert.Equal(8.25m, DatabaseExporter.JsonValue(8.25m, "decimal"));
        Assert.Null(DatabaseExporter.JsonValue(DBNull.Value, "nvarchar"));
    }

    [Fact]
    public void Retention_removes_only_old_daily_files_that_are_not_first_of_their_month()
    {
        var today = new DateOnly(2026, 12, 8);
        var daily = Enumerable.Range(0, 90).Select(i => BackupRetention.DailyName(today.AddDays(-i), ".json.gz")).ToList();
        string[] others = ["pre-migration-20200101-000000-Old.json.gz", "unipro-daily-notatka.json.gz", "unipro-daily-2020-01-02.db"];

        var expired = BackupRetention.Expired([.. daily, .. others], ".json.gz", today, 30);

        string[] keptOld = ["2026-09-10", "2026-10-01", "2026-11-01"];
        var expected = daily
            .Skip(31)
            .Where(name => !keptOld.Any(name.Contains));
        Assert.Equal(expected.Order(), expired.Order());
    }

    [Fact]
    public async Task Daily_backup_is_uploaded_once_and_later_ticks_do_not_touch_the_database()
    {
        await using (var db = Context())
        {
            await db.Database.MigrateAsync();
        }

        store.Files["unipro-daily-2026-10-01.json.gz"] = [];
        store.Files["unipro-daily-2026-10-02.json.gz"] = [];
        store.Files["pre-migration-20261002-000000-X.json.gz"] = [];
        var service = Service();

        await service.RunDailyAsync(CancellationToken.None);
        await service.RunDailyAsync(CancellationToken.None);

        Assert.Equal(1, scopesWithDatabase);
        Assert.Equal(
            ["pre-migration-20261002-000000-X.json.gz", "unipro-daily-2026-10-01.json.gz", "unipro-daily-2026-12-08.json.gz"],
            store.Files.Keys.Order());
        Assert.True(Tables(store.Files["unipro-daily-2026-12-08.json.gz"]).TryGetProperty("Orders", out _));
    }

    [Theory]
    [InlineData(false, "UseDevelopmentStorage=true")]
    [InlineData(true, "")]
    public async Task Disabled_or_unconfigured_backup_does_nothing(bool enabled, string connectionString)
    {
        await using var db = Context();
        await MigrateToPrevious(db);
        var service = Service(new() { Enabled = enabled, ConnectionString = connectionString });

        await service.RunDailyAsync(CancellationToken.None);

        Assert.Null(await service.BackupBeforeMigrationAsync(db));
        Assert.Empty(store.Files);
    }

    [Fact]
    public async Task Empty_or_up_to_date_database_has_no_pre_migration_backup()
    {
        await using var db = Context();
        var service = Service();

        Assert.Null(await service.BackupBeforeMigrationAsync(db));
        await db.Database.MigrateAsync();
        Assert.Null(await service.BackupBeforeMigrationAsync(db));
        Assert.Empty(store.Files);
    }

    [Fact]
    public async Task Pending_migration_is_preceded_by_export_of_the_old_schema()
    {
        await using var db = Context();
        var pending = await MigrateToPrevious(db);

        var name = await Service().BackupBeforeMigrationAsync(db);

        Assert.Equal($"pre-migration-20261208-130000-{pending[(pending.IndexOf('_') + 1)..]}.json.gz", name);
        Assert.True(Tables(store.Files[name!]).TryGetProperty("Orders", out _));
    }

    [Fact]
    public async Task Failed_pre_migration_backup_stops_the_startup()
    {
        await using var db = Context();
        await MigrateToPrevious(db);
        store.Fail = true;

        await Assert.ThrowsAsync<IOException>(() => Service().BackupBeforeMigrationAsync(db));
    }

    private static async Task<string> MigrateToPrevious(AppDbContext db)
    {
        var migrations = db.Database.GetMigrations().ToList();
        await db.GetService<IMigrator>().MigrateAsync(migrations[^2]);
        return migrations[^1];
    }

    private static JsonElement Tables(byte[] content)
    {
        using var gzip = new GZipStream(new MemoryStream(content), CompressionMode.Decompress);
        return JsonDocument.Parse(gzip).RootElement.GetProperty("tables");
    }

    private AppDbContext Context() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);

    private BlobBackupService Service(BlobBackupOptions? options = null) => new(
        store,
        services.GetRequiredService<IServiceScopeFactory>(),
        Options.Create(options ?? new() { Enabled = true, ConnectionString = "UseDevelopmentStorage=true" }),
        clock,
        NullLogger<BlobBackupService>.Instance);

    private sealed class FakeStore : IBackupStore
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public bool Fail { get; set; }

        public Task<IReadOnlyList<string>> ListAsync(string prefix, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. Files.Keys.Where(x => x.StartsWith(prefix))]);

        public Task UploadAsync(string name, Stream content, CancellationToken ct)
        {
            if (Fail)
            {
                throw new IOException("Blob niedostępny");
            }

            using var copy = new MemoryStream();
            content.CopyTo(copy);
            Files[name] = copy.ToArray();
            return Task.CompletedTask;
        }

        public Task DeleteAsync(string name, CancellationToken ct)
        {
            Files.Remove(name);
            return Task.CompletedTask;
        }
    }
}
