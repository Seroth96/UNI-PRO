using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderShipping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PaidAt",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReadyToShipAt",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ShippedAt",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE Orders
                SET ShippedAt = (
                    SELECT COALESCE(s.CompletedAt, '2000-01-01 00:00:00')
                    FROM OrderStages s
                    JOIN ProductionStages p ON p.Id = s.ProductionStageId
                    WHERE s.OrderId = Orders.Id AND p.Code = 'GOT' AND s.Status = 'Done')
                WHERE EXISTS (
                    SELECT 1
                    FROM OrderStages s
                    JOIN ProductionStages p ON p.Id = s.ProductionStageId
                    WHERE s.OrderId = Orders.Id AND p.Code = 'GOT' AND s.Status = 'Done');
                """);

            migrationBuilder.Sql("UPDATE Orders SET ReadyToShipAt = ShippedAt, PaidAt = ShippedAt WHERE ShippedAt IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaidAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ReadyToShipAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippedAt",
                table: "Orders");
        }
    }
}
