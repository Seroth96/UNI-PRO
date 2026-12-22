using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Backend.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Internal;
using RestoreBackup;

namespace Backend.Tests;

public sealed class RestoreBackupTests : IDisposable
{
    private const string UnreachableServer = "Server=example.invalid;Initial Catalog=secretname;Connect Timeout=1";

    private static readonly string[] SyntheticValues =
        ["Firma Syntetyczna", "Wentylator testowy", "notatka zażółć", "Imię Testowe", "Nazwisko Testowe"];

    private readonly string directory = Directory.CreateTempSubdirectory("unipro-restore-").FullName;
    private readonly List<string> databases = [];

    public void Dispose()
    {
        databases.ForEach(SqlServerTestSupport.Drop);
        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public async Task Missing_connection_string_or_path_prints_usage()
    {
        var withoutConnection = await Run(["backup.json.gz"], null);
        var withoutPath = await Run([], UnreachableServer);
        var withUnknownFlag = await Run(["backup.json.gz", "--force"], UnreachableServer);

        Assert.All([withoutConnection, withoutPath, withUnknownFlag], x => Assert.Equal(2, x.Code));
        Assert.Contains("UNIPRO_RESTORE_SQLSERVER", withoutConnection.Errors);
    }

    [Theory]
    [InlineData("to nie jest gzip", false)]
    [InlineData("to nie jest json", true)]
    [InlineData("""{"formatVersion":2,"createdAtUtc":"2026-12-01T00:00:00Z","tables":{}}""", true)]
    [InlineData("""{"formatVersion":1,"createdAtUtc":"2026-12-01T00:00:00Z","tables":{}}""", true)]
    [InlineData("""{"formatVersion":1,"createdAtUtc":"2026-12-01T00:00:00Z","tables":{"__EFMigrationsHistory":[{"MigrationId":"29990101000000_FromTheFuture"}]}}""", true)]
    public async Task Invalid_backup_is_refused_before_connecting(string content, bool compress)
    {
        var path = Write(compress ? Compress(content) : Encoding.UTF8.GetBytes(content));

        var result = await Run([path], UnreachableServer);

        Assert.Equal(1, result.Code);
        Assert.StartsWith("Przerwano: ", result.Errors);
        Assert.DoesNotContain("Próba połączenia", result.Errors);
    }

    [Fact]
    public async Task Unreachable_database_is_retried_six_times_without_leaking_its_address()
    {
        await using var db = Restore.Context(UnreachableServer);
        var migration = db.Database.GetMigrations().First();
        var path = Write(Compress(
            $$$"""{"formatVersion":1,"createdAtUtc":"2026-12-01T00:00:00Z","tables":{"__EFMigrationsHistory":[{"MigrationId":"{{{migration}}}"}]}}"""));

        var result = await Run([path], UnreachableServer);

        Assert.Equal(1, result.Code);
        Assert.Contains("Próba połączenia 6/6", result.Errors);
        Assert.DoesNotContain("example.invalid", result.Output + result.Errors);
        Assert.DoesNotContain("secretname", result.Output + result.Errors);
    }

    [SqlServerFact]
    public async Task Backup_is_restored_one_to_one_into_a_staging_database()
    {
        var source = await SeededDatabase();
        var content = await Export(source);
        var target = NewDatabase("-staging");
        await using (var db = SqlServerTestSupport.Context(target))
        {
            await db.Database.MigrateAsync();
            db.Employees.Add(new Employee { FirstName = "Do", LastName = "Usunięcia" });
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE Leftover (Id int NOT NULL)");
        }

        var result = await Run([Write(content)], target);

        Assert.Equal(0, result.Code);
        Assert.Empty(result.Errors);
        Assert.Contains("kopia.json.gz", result.Output);
        Assert.Contains("Orders: 2", result.Output);
        Assert.Contains("Migracja po odtworzeniu: ", result.Output);
        AssertNothingLeaked(result, target);
        AssertSameTables(content, await Export(target));

        await using var restored = SqlServerTestSupport.Context(target);
        Assert.Empty(await restored.Database.GetPendingMigrationsAsync());
        Assert.Equal(0, await Scalar(restored, "SELECT COUNT(*) AS [Value] FROM sys.foreign_keys WHERE is_disabled = 1 OR is_not_trusted = 1"));
        var maxId = await restored.Employees.MaxAsync(x => x.Id);
        var added = new Employee { FirstName = "Nowy", LastName = "Pracownik" };
        restored.Employees.Add(added);
        await restored.SaveChangesAsync();
        Assert.True(added.Id > maxId);
    }

    [SqlServerFact]
    public async Task Database_without_staging_suffix_is_refused_and_left_untouched()
    {
        var content = await Export(await SeededDatabase());
        var target = NewDatabase("");
        await using var db = SqlServerTestSupport.Context(target);
        await db.Database.MigrateAsync();

        var result = await Run([Write(content)], target);

        Assert.Equal(1, result.Code);
        Assert.Contains("-staging", result.Errors);
        AssertNothingLeaked(result, target);
        Assert.Equal(0, await db.Orders.CountAsync());
        Assert.Equal(3, await db.Materials.CountAsync());
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
    }

    [SqlServerFact]
    public async Task Flag_allows_restoring_into_a_database_without_staging_suffix()
    {
        var content = await Export(await SeededDatabase());
        var target = NewDatabase("");
        await using var db = SqlServerTestSupport.Context(target);
        await db.Database.EnsureCreatedAsync();

        var result = await Run([Write(content), "--allow-non-staging"], target);

        Assert.Equal(0, result.Code);
        AssertSameTables(content, await Export(target));
    }

    [SqlServerTheory]
    [InlineData("AttendanceEntries", "EmployeeId", "999999", "547", "weryfikacja kluczy obcych w tabeli AttendanceEntries")]
    [InlineData("Materials", "Code", "\"CZ\"", "2601", "wstawianie do tabeli Materials")]
    public async Task Sql_error_rolls_back_and_reports_only_number_and_table(
        string table, string column, string json, string number, string stage)
    {
        var content = Tamper(await Export(await SeededDatabase()), tables =>
            tables[table]!.AsArray()[^1]![column] = JsonNode.Parse(json));
        var target = NewDatabase("-staging");
        await using var db = SqlServerTestSupport.Context(target);
        await db.Database.EnsureCreatedAsync();

        var result = await Run([Write(content)], target);

        Assert.Equal(1, result.Code);
        Assert.Contains(stage, result.Errors);
        Assert.Contains($"Błąd SQL {number}", result.Errors);
        AssertNothingLeaked(result, target);
        Assert.Equal(0, await db.Orders.CountAsync());
        Assert.Equal(0, await db.Employees.CountAsync());
    }

    [SqlServerFact]
    public async Task Columns_different_from_the_schema_are_refused()
    {
        var content = Tamper(await Export(await SeededDatabase()), tables =>
            tables["Orders"]!.AsArray()[0]!.AsObject().Remove("Company"));
        var target = NewDatabase("-staging");
        await using var db = SqlServerTestSupport.Context(target);
        await db.Database.EnsureCreatedAsync();

        var result = await Run([Write(content)], target);

        Assert.Equal(1, result.Code);
        Assert.Contains("tabeli Orders", result.Errors);
        AssertNothingLeaked(result, target);
        Assert.Equal(0, await db.Orders.CountAsync());
    }

    [SqlServerFact]
    public async Task Backup_without_employee_rates_is_restored_with_an_empty_history()
    {
        var source = NewDatabase("");
        await using (var old = SqlServerTestSupport.Context(source))
        {
            var beforeRates = old.Database.GetMigrations().TakeWhile(x => !x.EndsWith("_AddEmployeeRates", StringComparison.Ordinal)).Last();
            await old.GetService<IMigrator>().MigrateAsync(beforeRates);
            await old.Database.ExecuteSqlRawAsync(
                "INSERT INTO Employees (FirstName, LastName, IsActive, DisplayOrder, RemovedAt) VALUES (N'A', N'Test', 1, 0, NULL), (N'B', N'Test', 1, 1, SYSUTCDATETIME())");
        }

        var content = await Export(source);
        Assert.Null(Tables(content)["EmployeeRates"]);
        var target = NewDatabase("-staging");
        await using var db = SqlServerTestSupport.Context(target);
        await db.Database.EnsureCreatedAsync();

        var result = await Run([Write(content)], target);

        Assert.Equal(0, result.Code);
        Assert.Equal(2, await db.Employees.CountAsync());
        Assert.Empty(await db.EmployeeRates.AsNoTracking().ToListAsync());
    }

    [SqlServerFact]
    public async Task Migrations_newer_than_the_backup_are_applied_to_the_restored_data()
    {
        var content = await Export(await SeededDatabase());
        var target = NewDatabase("-staging");
        await using var db = SqlServerTestSupport.Context(target);
        await db.Database.EnsureCreatedAsync();

        var result = await Run([Write(content)], target, ContextWithNewerMigration);

        Assert.Equal(0, result.Code);
        Assert.Contains($"Migracja w kopii: {db.Database.GetMigrations().Last()}", result.Output);
        Assert.Contains($"Migracja po odtworzeniu: {NewerMigration.Id}", result.Output);
        Assert.Equal(1, await Scalar(db, "SELECT COUNT(*) AS [Value] FROM Employees WHERE CopiedLastName = N'Nazwisko Testowe'"));
        Assert.Equal(0, await Scalar(db, "SELECT COUNT(*) AS [Value] FROM Employees WHERE CopiedLastName IS NULL"));
        Assert.Equal(2, await db.Orders.CountAsync());
    }

    private static SqlServerAppDbContext ContextWithNewerMigration(string connectionString)
    {
        var options = new DbContextOptionsBuilder<SqlServerAppDbContext>().UseAzureSqlServer(connectionString);
#pragma warning disable EF1001
        options.ReplaceService<IMigrationsAssembly, AssemblyWithNewerMigration>();
#pragma warning restore EF1001
        return new SqlServerAppDbContext((DbContextOptions<SqlServerAppDbContext>)options.Options);
    }

    private static async Task<(int Code, string Output, string Errors)> Run(
        string[] args, string? connectionString, Func<string, SqlServerAppDbContext>? contextFactory = null)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var delays = Enumerable.Repeat(TimeSpan.Zero, 5).ToArray();
        var code = await RestoreCli.RunAsync(args, connectionString, output, errors, delays, contextFactory);
        return (code, output.ToString(), errors.ToString());
    }

    private static void AssertNothingLeaked((int Code, string Output, string Errors) result, string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var text = result.Output + result.Errors;
        foreach (var secret in SyntheticValues.Append(builder.InitialCatalog).Append(builder.DataSource).Append(builder.Password))
        {
            if (!string.IsNullOrEmpty(secret))
            {
                Assert.DoesNotContain(secret, text);
            }
        }
    }

    private async Task<string> SeededDatabase()
    {
        var connectionString = NewDatabase("");
        await using var db = SqlServerTestSupport.Context(connectionString);
        await db.Database.MigrateAsync();

        var fanType = await db.FanTypes.OrderBy(x => x.Id).FirstAsync();
        var part = await db.CuttingParts.OrderBy(x => x.Id).FirstAsync();
        var stage = await db.ProductionStages.OrderBy(x => x.Id).FirstAsync();
        var material = new Material { Code = "ALU", Name = "Aluminium", DisplayOrder = 9, RemovedAt = Moment() };
        db.Materials.Add(material);

        var unused = new Employee { FirstName = "Luka", LastName = "Luka" };
        db.Employees.Add(unused);
        await db.SaveChangesAsync();
        await db.Employees.Where(x => x.Id == unused.Id).ExecuteDeleteAsync();
        db.ChangeTracker.Clear();

        var multi = Order(1, fanType.Id, 1);
        multi.Quantity = 2;
        multi.Notes = "notatka zażółć";
        multi.MotorNote = null;
        multi.Stages = [new OrderStage { ProductionStageId = stage.Id, Status = ProductionTaskStatus.Done, CompletedAt = Moment() }];
        multi.CuttingParts = [new OrderCuttingPart { CuttingPartId = part.Id, Status = ProductionTaskStatus.InProgress }];
        multi.UnitStages = [.. Enumerable.Range(1, 2).Select(x => new OrderUnitStage
        {
            UnitNumber = x,
            ProductionStageId = stage.Id,
            Status = ProductionTaskStatus.Done,
        })];
        multi.UnitCuttingParts = [.. Enumerable.Range(1, 2).Select(x => new OrderUnitCuttingPart
        {
            UnitNumber = x,
            CuttingPartId = part.Id,
            Status = ProductionTaskStatus.NotApplicable,
        })];
        multi.UnitShippings = [.. Enumerable.Range(1, 2).Select(x => new OrderUnitShipping
        {
            UnitNumber = x,
            ReadyToShipAt = Moment(),
            PaidAt = x == 1 ? Moment() : null,
        })];
        multi.NumberHistory = [new OrderNumberHistory { Month = "2026-11", Number = 7 }];

        var removed = Order(2, fanType.Id, 1);
        removed.RemovedAt = Moment();
        removed.ShippedAt = Moment();
        db.Orders.AddRange(multi, removed);

        var employee = new Employee { FirstName = "Imię Testowe", LastName = "Nazwisko Testowe", IsActive = false };
        employee.Entries =
        [
            new AttendanceEntry
            {
                Date = new DateOnly(2026, 12, 1),
                Status = AttendanceStatus.Present,
                Hours = 7.25m,
                StartTime = new TimeOnly(7, 0),
                EndTime = new TimeOnly(14, 15),
            },
            new AttendanceEntry { Date = new DateOnly(2026, 12, 2), Status = AttendanceStatus.Vacation, RemovedAt = Moment() },
            new AttendanceEntry { Date = new DateOnly(2026, 12, 2), Status = AttendanceStatus.SickLeave },
        ];
        employee.Rates =
        [
            new EmployeeRate { EffectiveFrom = new DateOnly(2026, 1, 1), HourlyRate = 0m, HourlyBonusRate = 2m },
            new EmployeeRate { EffectiveFrom = new DateOnly(2026, 12, 1), HourlyRate = 12.34m, HourlyBonusRate = 0.5m, RemovedAt = Moment() },
            new EmployeeRate { EffectiveFrom = new DateOnly(2026, 12, 1), HourlyRate = 11.11m, HourlyBonusRate = 2m },
        ];
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        return connectionString;
    }

    private static Order Order(int number, int fanTypeId, int materialId) => new()
    {
        OrderNumber = number,
        ModelOrService = "Wentylator testowy",
        FanTypeId = fanTypeId,
        MaterialId = materialId,
        Company = "Firma Syntetyczna",
        Quantity = 1,
        Deadline = new DateOnly(2026, 12, 31),
        ProductionMonth = "2026-12",
        NumberedMonth = "2026-12",
        CreatedAt = new DateTimeOffset(2026, 12, 1, 10, 30, 0, TimeSpan.FromHours(2)).AddTicks(1234567),
    };

    private static DateTime Moment() => new DateTime(2026, 12, 2, 8, 15, 30, DateTimeKind.Utc).AddTicks(7654321);

    private static async Task<byte[]> Export(string connectionString)
    {
        await using var db = SqlServerTestSupport.Context(connectionString);
        return await DatabaseExporter.ExportAsync(db, DateTimeOffset.UtcNow, CancellationToken.None);
    }

    private static async Task<int> Scalar(DbContext db, string sql) =>
        (await db.Database.SqlQueryRaw<int>(sql).ToListAsync())[0];

    private static JsonNode Tables(byte[] content)
    {
        using var gzip = new GZipStream(new MemoryStream(content), CompressionMode.Decompress);
        return JsonNode.Parse(gzip)!["tables"]!;
    }

    private static void AssertSameTables(byte[] expected, byte[] actual)
    {
        var expectedTables = Tables(expected).AsObject();
        var actualTables = Tables(actual).AsObject();
        Assert.Equal(expectedTables.Select(x => x.Key), actualTables.Select(x => x.Key));
        foreach (var (name, rows) in expectedTables)
        {
            Assert.NotEmpty(rows!.AsArray());
            Assert.Equal(Sorted(rows), Sorted(actualTables[name]!));
        }
    }

    private static string[] Sorted(JsonNode rows) =>
        [.. rows.AsArray().Select(x => x!.ToJsonString()).Order(StringComparer.Ordinal)];

    private static byte[] Tamper(byte[] content, Action<JsonNode> change)
    {
        using var gzip = new GZipStream(new MemoryStream(content), CompressionMode.Decompress);
        var root = JsonNode.Parse(gzip)!;
        change(root["tables"]!);
        return Compress(root.ToJsonString());
    }

    private static byte[] Compress(string content)
    {
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionMode.Compress, leaveOpen: true))
        {
            gzip.Write(Encoding.UTF8.GetBytes(content));
        }

        return buffer.ToArray();
    }

    private string Write(byte[] content)
    {
        var path = Path.Combine(directory, "kopia.json.gz");
        File.WriteAllBytes(path, content);
        return path;
    }

    private string NewDatabase(string suffix)
    {
        var builder = new SqlConnectionStringBuilder(SqlServerTestSupport.NewDatabase());
        builder.InitialCatalog += suffix;
        databases.Add(builder.ConnectionString);
        return databases[^1];
    }

    [Migration(Id)]
    private sealed class NewerMigration : Migration
    {
        public const string Id = "29990101000000_AddedAfterTheBackup";

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE [Employees] ADD [CopiedLastName] nvarchar(64) NULL;");
            migrationBuilder.Sql("EXEC(N'UPDATE [Employees] SET [CopiedLastName] = [LastName]');");
        }
    }

#pragma warning disable EF1001
    private sealed class AssemblyWithNewerMigration(
        ICurrentDbContext currentContext,
        IDbContextOptions options,
        IMigrationsIdGenerator idGenerator,
        IDiagnosticsLogger<DbLoggerCategory.Migrations> logger)
        : MigrationsAssembly(currentContext, options, idGenerator, logger)
    {
        public override IReadOnlyDictionary<string, TypeInfo> Migrations =>
            new SortedList<string, TypeInfo>(base.Migrations.ToDictionary())
            {
                [NewerMigration.Id] = typeof(NewerMigration).GetTypeInfo(),
            };
    }
#pragma warning restore EF1001
}
