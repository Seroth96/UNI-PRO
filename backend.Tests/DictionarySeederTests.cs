using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests;

public class DictionarySeederTests
{
    [Fact]
    public async Task SeedAsync_IsIdempotent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.MigrateAsync();

        await DictionarySeeder.SeedAsync(db);
        var afterFirstSeed = await CountRecords(db);
        await DictionarySeeder.SeedAsync(db);
        var afterSecondSeed = await CountRecords(db);

        Assert.Equal((3, 26, 38, 8), afterFirstSeed);
        Assert.Equal(afterFirstSeed, afterSecondSeed);
    }

    [Fact]
    public async Task SeedAsync_RestoresMissingRecordsWithoutDuplicatingExistingOnes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.MigrateAsync();
        await DictionarySeeder.SeedAsync(db);

        db.ProductionStages.Remove(await db.ProductionStages.SingleAsync(x => x.Code == "GOT"));
        await db.SaveChangesAsync();
        await DictionarySeeder.SeedAsync(db);

        Assert.Equal((3, 26, 38, 8), await CountRecords(db));
    }

    [Fact]
    public async Task SeedAsync_GroupsPairedPartsIntoSevenColumnGroups()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.MigrateAsync();
        await DictionarySeeder.SeedAsync(db);

        var groups = await db.CuttingParts
            .Where(x => x.ColumnGroup != null)
            .GroupBy(x => x.ColumnGroup)
            .Select(x => new { x.Key, Count = x.Count() })
            .ToListAsync();

        Assert.Equal(7, groups.Count);
        Assert.All(groups, group => Assert.Equal(2, group.Count));
    }

    private static AppDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);

    private static async Task<(int FanTypes, int CuttingParts, int FanTypeParts, int ProductionStages)> CountRecords(AppDbContext db) =>
        (await db.FanTypes.CountAsync(), await db.CuttingParts.CountAsync(), await db.FanTypeParts.CountAsync(), await db.ProductionStages.CountAsync());
}
