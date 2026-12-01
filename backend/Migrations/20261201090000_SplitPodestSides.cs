using Backend.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261201090000_SplitPodestSides")]
    public partial class SplitPodestSides : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            Split(migrationBuilder, "Pb", "Podest boki 1 i 2", "Pb1", "Podest bok 1", "Pb2", "Podest bok 2");
            Split(migrationBuilder, "PBS", "Płyta boczna silnika 1 i 2 WPM", "PBS1", "Płyta boczna silnika 1 WPM", "PBS2", "Płyta boczna silnika 2 WPM");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }

        private static void Split(MigrationBuilder migrationBuilder, string code, string oldName, string firstCode, string firstName, string secondCode, string secondName)
        {
            var original = $"(SELECT Id FROM CuttingParts WHERE Code = '{code}' AND Name = '{oldName}')";
            var second = $"(SELECT Id FROM CuttingParts WHERE Code = '{secondCode}' AND ColumnGroup = '{code}')";
            var free = $"NOT EXISTS (SELECT 1 FROM CuttingParts WHERE Code IN ('{firstCode}', '{secondCode}'))";

            migrationBuilder.Sql($"UPDATE CuttingParts SET DisplayOrder = DisplayOrder + 1 WHERE {free} AND DisplayOrder > (SELECT DisplayOrder FROM CuttingParts WHERE Id = {original})");
            migrationBuilder.Sql(
                $"INSERT INTO CuttingParts (Code, Name, IsCnc, DisplayOrder, ColumnGroup, RemovedAt) " +
                $"SELECT '{secondCode}', '{secondName}', IsCnc, DisplayOrder + 1, '{code}', RemovedAt FROM CuttingParts WHERE Id = {original} AND {free}");
            migrationBuilder.Sql(
                $"INSERT INTO FanTypeParts (FanTypeId, CuttingPartId, IsDefault) " +
                $"SELECT FanTypeId, {second}, IsDefault FROM FanTypeParts WHERE CuttingPartId = {original} AND {second} IS NOT NULL");
            migrationBuilder.Sql(
                $"INSERT INTO OrderCuttingParts (OrderId, CuttingPartId, Status) " +
                $"SELECT OrderId, {second}, Status FROM OrderCuttingParts WHERE CuttingPartId = {original} AND {second} IS NOT NULL");
            migrationBuilder.Sql(
                $"INSERT INTO OrderUnitCuttingParts (OrderId, UnitNumber, CuttingPartId, Status, RemovedAt) " +
                $"SELECT OrderId, UnitNumber, {second}, Status, RemovedAt FROM OrderUnitCuttingParts WHERE CuttingPartId = {original} AND {second} IS NOT NULL");
            migrationBuilder.Sql(
                $"UPDATE CuttingParts SET Code = '{firstCode}', Name = '{firstName}', ColumnGroup = '{code}' WHERE Id = {original} AND {second} IS NOT NULL");
        }
    }
}
