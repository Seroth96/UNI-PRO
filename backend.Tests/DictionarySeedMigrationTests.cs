using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests;

public class DictionarySeedMigrationTests
{
    [Fact]
    public async Task Migrate_SeedsAllDictionaries()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);

        await db.Database.MigrateAsync();

        Assert.Equal((3, 26, 38, 8), await CountRecords(db));
    }

    [Fact]
    public async Task Migrate_RunningTwice_DoesNotDuplicateRecords()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);

        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();

        Assert.Equal((3, 26, 38, 8), await CountRecords(db));
    }

    [Fact]
    public async Task Migrate_DoesNotOverwriteLaterChangesToSeededRecords()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.MigrateAsync();

        var stage = await db.ProductionStages.SingleAsync(x => x.Code == "GOT");
        stage.Name = "Zmieniona nazwa";
        await db.SaveChangesAsync();
        await db.Database.MigrateAsync();

        await using var verification = CreateContext(connection);
        Assert.Equal("Zmieniona nazwa", (await verification.ProductionStages.SingleAsync(x => x.Code == "GOT")).Name);
    }

    [Fact]
    public async Task Migrate_GroupsPairedPartsIntoSevenColumnGroups()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.MigrateAsync();

        var groups = await db.CuttingParts
            .Where(x => x.ColumnGroup != null)
            .GroupBy(x => x.ColumnGroup)
            .Select(x => new { x.Key, Count = x.Count() })
            .ToListAsync();

        Assert.Equal(7, groups.Count);
        Assert.All(groups, group => Assert.Equal(2, group.Count));
    }

    private static async Task<SqliteConnection> OpenConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static AppDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);

    private static async Task<(int FanTypes, int CuttingParts, int FanTypeParts, int ProductionStages)> CountRecords(AppDbContext db) =>
        (await db.FanTypes.CountAsync(), await db.CuttingParts.CountAsync(), await db.FanTypeParts.CountAsync(), await db.ProductionStages.CountAsync());
}
