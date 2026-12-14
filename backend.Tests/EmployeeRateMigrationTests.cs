using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Backend.Tests;

public class EmployeeRateMigrationTests
{
    [Fact]
    public async Task Sqlite_migration_gives_every_employee_a_starting_rate()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);

        await AssertBackfill(db);
    }

    [SqlServerFact]
    public async Task Sql_server_migration_gives_every_employee_a_starting_rate()
    {
        var connectionString = SqlServerTestSupport.NewDatabase();
        try
        {
            await using var db = SqlServerTestSupport.Context(connectionString);
            await AssertBackfill(db);
        }
        finally
        {
            SqlServerTestSupport.Drop(connectionString);
        }
    }

    private static async Task AssertBackfill(AppDbContext db)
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
        var employees = await db.Employees.AsNoTracking().OrderBy(x => x.Id).ToListAsync();
        var rates = await db.EmployeeRates.AsNoTracking().OrderBy(x => x.EmployeeId).ToListAsync();
        Assert.Equal(2, employees.Count);
        Assert.Equal(employees.Select(x => x.Id), rates.Select(x => x.EmployeeId));
        Assert.All(rates, x =>
        {
            Assert.Equal(new DateOnly(2000, 1, 1), x.EffectiveFrom);
            Assert.Equal(0m, x.HourlyRate);
            Assert.Equal(2m, x.HourlyBonusRate);
            Assert.Null(x.RemovedAt);
        });
    }
}
