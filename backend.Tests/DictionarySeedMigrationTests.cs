using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Backend.Tests;

public class DictionarySeedMigrationTests
{
    [Fact]
    public async Task Migrate_SeedsAllDictionaries()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);

        await db.Database.MigrateAsync();

        Assert.Equal((4, 28, 40, 8), await CountRecords(db));
    }

    [Fact]
    public async Task Migrate_RunningTwice_DoesNotDuplicateRecords()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);

        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();

        Assert.Equal((4, 28, 40, 8), await CountRecords(db));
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
    public async Task Migrate_GroupsPairedPartsIntoEightColumnGroups()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);
        await db.Database.MigrateAsync();

        var groups = await db.CuttingParts
            .Where(x => x.ColumnGroup != null)
            .GroupBy(x => x.ColumnGroup)
            .Select(x => new { x.Key, Count = x.Count() })
            .ToListAsync();

        Assert.Equal(8, groups.Count);
        Assert.All(groups, group => Assert.Equal(2, group.Count));
    }

    [Fact]
    public async Task Migrate_SeedsMaterialsWithBlackSteelAsDefault()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);

        await db.Database.MigrateAsync();

        var materials = await db.Materials.OrderBy(x => x.DisplayOrder).ToListAsync();
        Assert.Equal(["CZ", "304", "316"], materials.Select(x => x.Code));
        Assert.Equal("CZ", Assert.Single(materials, x => x.IsDefault).Code);
    }

    [Fact]
    public async Task Migrate_AddsTransportFanWithoutDefaultPartsAndRenamesFanTypes()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);

        await db.Database.MigrateAsync();

        var fanTypes = await db.FanTypes.OrderBy(x => x.DisplayOrder).ToListAsync();
        Assert.Equal(["WP", "WPM", "WT", "USLUGA"], fanTypes.Select(x => x.Code));
        Assert.Equal("Wentylator promieniowy", fanTypes[0].Name);
        Assert.Equal("Wentylator promieniowy modułowy do zabudowy", fanTypes[1].Name);
        var transport = fanTypes.Single(x => x.Code == "WT");
        Assert.False(await db.FanTypeParts.AnyAsync(x => x.FanTypeId == transport.Id));
    }

    [Fact]
    public async Task Migrate_AssignsBlackSteelToOrdersCreatedBeforeMaterialsExisted()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);
        await db.GetService<IMigrator>().MigrateAsync("20261130174831_AddOrders");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Orders (OrderNumber, ModelOrService, FanTypeId, Company, Quantity, Deadline, IsUrgent, ProductionMonth, IsArchived, CreatedAt) " +
            "VALUES (1, 'WP-DEMO-100', 1, 'KLIENT-A', 1, '2026-12-15', 0, '2026-11', 0, '2026-11-01T10:00:00+00:00')");

        await db.Database.MigrateAsync();

        var order = await db.Orders.Include(x => x.Material).SingleAsync();
        Assert.Equal("CZ", order.Material.Code);
        Assert.Equal("KLIENT-A", order.Company);
    }

    [Fact]
    public async Task Migrate_CreatesUnitsForExistingMultiUnitOrdersByCopyingTheirStatuses()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);
        await db.GetService<IMigrator>().MigrateAsync("20261130205319_AddSoftDelete");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Orders (Id, OrderNumber, ModelOrService, FanTypeId, MaterialId, Company, Quantity, Deadline, IsUrgent, ProductionMonth, IsArchived, CreatedAt) VALUES " +
            "(1, 1, 'Wielosztukowe', 1, 1, 'KLIENT-A', 3, '2026-12-15', 0, '2026-11', 0, '2026-11-01T10:00:00+00:00'), " +
            "(2, 2, 'Jednosztukowe', 1, 1, 'KLIENT-A', 1, '2026-12-15', 0, '2026-11', 0, '2026-11-01T10:00:00+00:00')");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO OrderStages (OrderId, ProductionStageId, Status) VALUES (1, 1, 'Done'), (1, 2, 'InProgress'), (2, 1, 'Done')");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO OrderCuttingParts (OrderId, CuttingPartId, Status) VALUES (1, 1, 'Todo'), (1, 2, 'NotApplicable'), (2, 1, 'Done')");

        await db.Database.MigrateAsync();

        var stages = await db.OrderUnitStages.Where(x => x.OrderId == 1).OrderBy(x => x.UnitNumber).ThenBy(x => x.ProductionStageId).ToListAsync();
        Assert.Equal([1, 1, 2, 2, 3, 3], stages.Select(x => x.UnitNumber));
        Assert.Equal([ProductionTaskStatus.Done, ProductionTaskStatus.InProgress], stages.Take(2).Select(x => x.Status));
        Assert.All(stages.GroupBy(x => x.ProductionStageId), group => Assert.Single(group.Select(x => x.Status).Distinct()));
        var parts = await db.OrderUnitCuttingParts.Where(x => x.OrderId == 1).ToListAsync();
        Assert.Equal(6, parts.Count);
        Assert.Equal(3, parts.Count(x => x.CuttingPartId == 2 && x.Status == ProductionTaskStatus.NotApplicable));
        Assert.All(parts, part => Assert.Null(part.RemovedAt));
        Assert.False(await db.OrderUnitStages.AnyAsync(x => x.OrderId == 2));
        Assert.False(await db.OrderUnitCuttingParts.AnyAsync(x => x.OrderId == 2));
    }

    [Fact]
    public async Task Migrate_DroppingArchiveColumnKeepsOrdersAndTheirRows()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);
        await db.GetService<IMigrator>().MigrateAsync("20261130212718_AddOrderUnits");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Orders (Id, OrderNumber, ModelOrService, FanTypeId, MaterialId, Company, Quantity, Deadline, IsUrgent, ProductionMonth, IsArchived, CreatedAt) VALUES " +
            "(1, 1, 'Zarchiwizowane', 1, 1, 'KLIENT-A', 2, '2026-12-15', 0, '2026-11', 1, '2026-11-01T10:00:00+00:00')");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO OrderStages (OrderId, ProductionStageId, Status) VALUES (1, 1, 'Done')");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO OrderUnitStages (OrderId, UnitNumber, ProductionStageId, Status) VALUES (1, 1, 1, 'Done'), (1, 2, 1, 'Todo')");

        await db.Database.MigrateAsync();

        var order = await db.Orders.SingleAsync();
        Assert.Equal("Zarchiwizowane", order.ModelOrService);
        Assert.Equal(2, order.Quantity);
        Assert.Equal(ProductionTaskStatus.Done, (await db.OrderStages.SingleAsync()).Status);
        Assert.Equal(2, await db.OrderUnitStages.CountAsync());
    }

    [Fact]
    public async Task Migrate_TreatsExistingOrdersWithFinishedFinalStageAsShipped()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);
        await db.GetService<IMigrator>().MigrateAsync("20261201064558_RemoveOrderArchive");
        var gotId = await db.ProductionStages.Where(x => x.Code == "GOT").Select(x => x.Id).SingleAsync();
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Orders (Id, OrderNumber, ModelOrService, FanTypeId, MaterialId, Company, Quantity, Deadline, IsUrgent, ProductionMonth, CreatedAt) VALUES " +
            "(1, 1, 'Gotowe z datą', 1, 1, 'KLIENT-A', 1, '2026-12-15', 0, '2026-11', '2026-11-01T10:00:00+00:00'), " +
            "(2, 2, 'Gotowe bez daty', 1, 1, 'KLIENT-A', 1, '2026-12-15', 0, '2026-11', '2026-11-01T10:00:00+00:00'), " +
            "(3, 3, 'W trakcie', 1, 1, 'KLIENT-A', 1, '2026-12-15', 0, '2026-11', '2026-11-01T10:00:00+00:00')");
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO OrderStages (OrderId, ProductionStageId, Status, CompletedAt) VALUES (1, {gotId}, 'Done', '2026-11-20 10:00:00'), (2, {gotId}, 'Done', NULL), (3, {gotId}, 'InProgress', NULL)");

        await db.Database.MigrateAsync();

        var orders = await db.Orders.OrderBy(x => x.Id).ToListAsync();
        Assert.Equal(new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc), orders[0].ShippedAt);
        Assert.Equal(orders[0].ShippedAt, orders[0].PaidAt);
        Assert.Equal(orders[0].ShippedAt, orders[0].ReadyToShipAt);
        Assert.NotNull(orders[1].ShippedAt);
        Assert.Null(orders[2].ShippedAt);
        Assert.Null(orders[2].ReadyToShipAt);
    }

    [Fact]
    public async Task Migrate_SplitsPodestPartsIntoSidesAndCopiesStatusesToExistingOrders()
    {
        await using var connection = await OpenConnection();
        await using var db = CreateContext(connection);
        await db.GetService<IMigrator>().MigrateAsync("20261201065201_AddOrderShipping");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Orders (Id, OrderNumber, ModelOrService, FanTypeId, MaterialId, Company, Quantity, Deadline, IsUrgent, ProductionMonth, CreatedAt) VALUES " +
            "(1, 1, 'Wielosztukowe', 1, 1, 'KLIENT-A', 2, '2026-12-15', 0, '2026-12', '2026-12-01T10:00:00+00:00')");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO OrderCuttingParts (OrderId, CuttingPartId, Status) VALUES (1, 18, 'Done'), (1, 19, 'NotApplicable')");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO OrderUnitCuttingParts (OrderId, UnitNumber, CuttingPartId, Status) VALUES (1, 1, 18, 'Done'), (1, 2, 18, 'Done')");

        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();

        var parts = await db.CuttingParts.OrderBy(x => x.DisplayOrder).ToListAsync();
        Assert.Equal(28, parts.Count);
        Assert.Equal(["Pn", "PNS", "Pb1", "Pb2", "PBS1", "PBS2", "KW"], parts.Skip(15).Take(7).Select(x => x.Code));
        Assert.Equal(parts.Select(x => x.DisplayOrder).Distinct().Count(), parts.Count);
        var pb2 = parts.Single(x => x.Code == "Pb2");
        var pbs2 = parts.Single(x => x.Code == "PBS2");
        Assert.Contains(await db.FanTypeParts.ToListAsync(), x => x.FanTypeId == 1 && x.CuttingPartId == pb2.Id);
        Assert.Contains(await db.FanTypeParts.ToListAsync(), x => x.FanTypeId == 2 && x.CuttingPartId == pbs2.Id);
        Assert.Equal(ProductionTaskStatus.Done, (await db.OrderCuttingParts.SingleAsync(x => x.CuttingPartId == pb2.Id)).Status);
        Assert.Equal(ProductionTaskStatus.NotApplicable, (await db.OrderCuttingParts.SingleAsync(x => x.CuttingPartId == pbs2.Id)).Status);
        Assert.Equal(2, await db.OrderUnitCuttingParts.CountAsync(x => x.CuttingPartId == pb2.Id && x.Status == ProductionTaskStatus.Done));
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
