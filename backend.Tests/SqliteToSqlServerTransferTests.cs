using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SqliteToSqlServer;

namespace Backend.Tests;

public sealed class SqliteToSqlServerTransferTests : IDisposable
{
    private const string UnreachableServer = "Server=example.invalid;Initial Catalog=unipro;Connect Timeout=1";

    private readonly SourceFactory source = new();
    private readonly List<string> databases = [];

    public void Dispose()
    {
        source.Dispose();
        databases.ForEach(SqlServerTestSupport.Drop);
    }

    [Fact]
    public async Task Source_without_all_migrations_is_refused_before_connecting()
    {
        await Seed();
        Execute("DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%AddOrderNumberHistory'");

        var error = await Assert.ThrowsAsync<TransferRefusedException>(() => Transfer.RunAsync(source.DatabasePath, UnreachableServer));

        Assert.Contains("AddOrderNumberHistory", error.Message);
    }

    [Fact]
    public async Task Data_that_does_not_fit_is_reported_before_connecting()
    {
        await Seed();
        Execute($"UPDATE Orders SET Company = '{new string('x', 301)}' WHERE Id = 1");
        Execute("UPDATE Materials SET Code = 'cz' WHERE Code = '316'");

        var error = await Assert.ThrowsAsync<TransferRefusedException>(() => Transfer.RunAsync(source.DatabasePath, UnreachableServer));

        Assert.Contains("Orders (Id=1), kolumna Company: 301 znaków, limit 300", error.Message);
        Assert.Contains("Materials: wartości różniące się tylko wielkością liter", error.Message);
    }

    [SqlServerFact]
    public async Task Fresh_dictionaries_are_identical_in_both_providers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var sqlite = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        await using var sqlServer = SqlServerTestSupport.Context(NewDatabase());
        await sqlite.Database.MigrateAsync();
        await sqlServer.Database.MigrateAsync();

        await AssertSameRows(sqlite, sqlServer);
    }

    [SqlServerFact]
    public async Task Everything_is_copied_one_to_one_and_the_application_reads_it_the_same_way()
    {
        var expected = await Seed();
        SqliteConnection.ClearAllPools();
        var hash = Hash();
        var target = NewDatabase();

        var report = await Transfer.RunAsync(source.DatabasePath, target);

        Assert.All(report, x => Assert.True(x.Matches, x.Table));
        Assert.Equal(15, report.Count);
        Assert.All(report, x => Assert.NotEqual(0, x.Source));
        Assert.Equal(hash, Hash());

        await using (var sqlite = SourceContext())
        await using (var sqlServer = SqlServerTestSupport.Context(target))
        {
            await AssertSameRows(sqlite, sqlServer);
        }

        using var factory = new TargetFactory(target);
        var client = factory.CreateClientAt(2026, 12, 8);
        Assert.Equal(expected, await Snapshot(client));

        var created = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: "2026-12"));
        await using var db = SqlServerTestSupport.Context(target);
        Assert.Equal(await db.Orders.MaxAsync(x => x.Id), created.Id);
        Assert.Equal(await db.Orders.CountAsync(), await db.Orders.Select(x => x.Id).Distinct().CountAsync());

        var refused = await Assert.ThrowsAsync<TransferRefusedException>(() => Transfer.RunAsync(source.DatabasePath, target));
        Assert.Contains("Orders", refused.Message);
        Assert.Equal(report.Single(x => x.Table == "Orders").Target + 1, await db.Orders.CountAsync());
    }

    [SqlServerFact]
    public async Task Target_with_only_a_removed_employee_is_refused()
    {
        await Seed();
        var target = NewDatabase();
        await using var db = SqlServerTestSupport.Context(target);
        await db.Database.MigrateAsync();
        db.Employees.Add(new Employee { FirstName = "Test", LastName = "Test", RemovedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<TransferRefusedException>(() => Transfer.RunAsync(source.DatabasePath, target));

        Assert.Contains("Employees: 1", error.Message);
        Assert.Equal(0, await db.Orders.CountAsync());
    }

    [SqlServerFact]
    public async Task Target_with_edited_dictionary_is_refused()
    {
        await Seed();
        var target = NewDatabase();
        await using var db = SqlServerTestSupport.Context(target);
        await db.Database.MigrateAsync();
        db.Materials.Add(new Material { Code = "ALU", Name = "Aluminium", DisplayOrder = 9 });
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<TransferRefusedException>(() => Transfer.RunAsync(source.DatabasePath, target));

        Assert.Contains("Materials", error.Message);
        Assert.Equal(4, await db.Materials.CountAsync());
    }

    [SqlServerFact]
    public async Task Failure_during_copy_rolls_everything_back()
    {
        await Seed();
        Execute("PRAGMA foreign_keys = OFF; INSERT INTO AttendanceEntries (EmployeeId, Date, Status) VALUES (999, '2026-12-01', 'Present')");
        var target = NewDatabase();

        await Assert.ThrowsAsync<DbUpdateException>(() => Transfer.RunAsync(source.DatabasePath, target));

        await using var db = SqlServerTestSupport.Context(target);
        Assert.Equal(0, await db.Orders.CountAsync());
        Assert.Equal(0, await db.Employees.CountAsync());
        Assert.Equal(3, await db.Materials.CountAsync());
        Assert.Equal(28, await db.CuttingParts.CountAsync());
    }

    [SqlServerFact]
    public async Task Export_from_sql_server_contains_all_rows()
    {
        await Seed();
        var target = NewDatabase();
        var report = await Transfer.RunAsync(source.DatabasePath, target);
        await using var db = SqlServerTestSupport.Context(target);

        var content = await DatabaseExporter.ExportAsync(db, DateTimeOffset.UtcNow, CancellationToken.None);

        using var gzip = new System.IO.Compression.GZipStream(new MemoryStream(content), System.IO.Compression.CompressionMode.Decompress);
        var tables = JsonDocument.Parse(gzip).RootElement.GetProperty("tables");
        Assert.All(report, x => Assert.Equal(x.Source, tables.GetProperty(x.Table).GetArrayLength()));
        var entry = tables.GetProperty("AttendanceEntries")[0];
        Assert.Equal("2026-12-01", entry.GetProperty("Date").GetString());
        Assert.Equal("07:00:00", entry.GetProperty("StartTime").GetString());
    }

    private async Task<string> Seed()
    {
        var client = source.CreateClientAt(2026, 11, 10);
        var wp = await client.GetFanTypeId("WP");
        var material = await Post(client, "/api/dictionaries/materials", new { code = "ALU", name = "Aluminium żółte", displayOrder = 9, isDefault = false });
        var first = await client.CreateOrder(OrdersTestSupport.OrderBody(wp, quantity: 3, materialId: material, notes: "zażółć gęślą jaźń"));
        var removed = await client.CreateOrder(OrdersTestSupport.OrderBody(wp, month: "2099-01", company: "Usunięta"));
        await client.SetStageStatus(first.Id, 1, "Done");
        await client.SetUnitStageStatus(first.Id, 2, 2, "InProgress");
        var got = first.Stages.Single(x => x.Code == "GOT");
        (await client.SetUnitStageStatus(first.Id, 1, got.StageId, "Done")).EnsureSuccessStatusCode();
        (await client.PatchAsJsonAsync($"/api/orders/{first.Id}/units/1/shipping", new { status = "ReadyToShip" })).EnsureSuccessStatusCode();
        (await client.DeleteAsync($"/api/orders/{removed.Id}")).EnsureSuccessStatusCode();
        var unused = await Post(client, "/api/dictionaries/materials", new { code = "TYT", name = "Tytan", displayOrder = 10, isDefault = false });
        (await client.DeleteAsync($"/api/dictionaries/materials/{unused}")).EnsureSuccessStatusCode();

        source.Clock.Set(2026, 12, 8);
        var employee = await Post(client, "/api/employees", new { firstName = "Łukasz", lastName = "Żak", displayOrder = 1 });
        (await client.PutAsJsonAsync($"/api/attendance/{employee}/2026-12-01", new { status = "Present", startTime = "07:00", endTime = "15:15" }))
            .EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/api/attendance/{employee}/2026-12-02", new { status = "Vacation" })).EnsureSuccessStatusCode();
        (await client.DeleteAsync($"/api/attendance/{employee}/2026-12-02")).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/api/attendance/{employee}/2026-12-02", new { status = "SickLeave" })).EnsureSuccessStatusCode();
        var rate = new { effectiveFrom = "2026-12-01", hourlyRate = 12.34m };
        var replaced = await Post(client, $"/api/employees/{employee}/rates", rate);
        (await client.DeleteAsync($"/api/employees/{employee}/rates/{replaced}")).EnsureSuccessStatusCode();
        await Post(client, $"/api/employees/{employee}/rates", rate);
        return await Snapshot(client);
    }

    private static async Task<int> Post(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<string> Snapshot(HttpClient client)
    {
        string[] urls =
        [
            "/api/orders?month=2026-11",
            "/api/orders?month=2026-12",
            "/api/orders/removed",
            "/api/orders?search=zażółć",
            "/api/dictionaries",
            "/api/employees",
            "/api/attendance?month=2026-12",
        ];
        List<string> responses = [];
        foreach (var url in urls)
        {
            responses.Add(await client.GetStringAsync(url));
        }

        return string.Join("\n", responses);
    }

    private static async Task AssertSameRows(AppDbContext expected, AppDbContext actual)
    {
        foreach (var type in actual.Model.GetEntityTypes())
        {
            var method = typeof(SqliteToSqlServerTransferTests)
                .GetMethod(nameof(Rows), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .MakeGenericMethod(type.ClrType);
            var expectedRows = await (Task<List<object>>)method.Invoke(null, [expected])!;
            var actualRows = await (Task<List<object>>)method.Invoke(null, [actual])!;
            Assert.Equal(Transfer.Fingerprint(type, expectedRows), Transfer.Fingerprint(type, actualRows));
        }
    }

    private static async Task<List<object>> Rows<T>(AppDbContext db) where T : class =>
        [.. await db.Set<T>().AsNoTracking().ToListAsync()];

    private string NewDatabase()
    {
        databases.Add(SqlServerTestSupport.NewDatabase());
        return databases[^1];
    }

    private AppDbContext SourceContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={source.DatabasePath}").Options);

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={source.DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private string Hash()
    {
        using var stream = new FileStream(source.DatabasePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private sealed class SourceFactory : ApiFactory
    {
        protected override string? SqlServerConnectionString => null;
    }

    private sealed class TargetFactory(string connectionString) : ApiFactory
    {
        protected override string? SqlServerConnectionString => connectionString;
    }
}
