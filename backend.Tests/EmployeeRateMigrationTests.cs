using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Backend.Tests;

public class EmployeeRateMigrationTests
{
    [Fact]
    public async Task Sqlite_rate_migration_adds_no_rates_and_keeps_attendance()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);

        await AssertRateMigration(db);
    }

    [SqlServerFact]
    public async Task Sql_server_rate_migration_adds_no_rates_and_keeps_attendance()
    {
        var connectionString = SqlServerTestSupport.NewDatabase();
        try
        {
            await using var db = SqlServerTestSupport.Context(connectionString);
            await AssertRateMigration(db);
        }
        finally
        {
            SqlServerTestSupport.Drop(connectionString);
        }
    }

    private static async Task AssertRateMigration(AppDbContext db)
    {
        var migrations = db.Database.GetMigrations().ToList();
        var index = migrations.FindIndex(x => x.EndsWith("_AddEmployeeRates", StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(migrations[index - 1]);
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Employees (FirstName, LastName, IsActive, DisplayOrder, RemovedAt) VALUES ('A', 'Test', 1, 0, NULL), ('B', 'Test', 0, 1, '2026-01-01 00:00:00')");

        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO AttendanceEntries (EmployeeId, Date, Status) SELECT Id, '2026-05-04', 'Vacation' FROM Employees");

        await db.Database.MigrateAsync();

        var entries = await db.AttendanceEntries.AsNoTracking().ToListAsync();
        Assert.Equal(2, entries.Count);
        Assert.All(entries, x => Assert.Null(x.RemovedAt));
        Assert.Equal(2, await db.Employees.CountAsync());
        Assert.Empty(await db.EmployeeRates.AsNoTracking().ToListAsync());
    }
}
