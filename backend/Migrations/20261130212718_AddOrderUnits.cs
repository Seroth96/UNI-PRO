using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderUnitCuttingParts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OrderId = table.Column<int>(type: "INTEGER", nullable: false),
                    UnitNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    CuttingPartId = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    RemovedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderUnitCuttingParts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderUnitCuttingParts_CuttingParts_CuttingPartId",
                        column: x => x.CuttingPartId,
                        principalTable: "CuttingParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderUnitCuttingParts_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrderUnitStages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OrderId = table.Column<int>(type: "INTEGER", nullable: false),
                    UnitNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductionStageId = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    RemovedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderUnitStages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderUnitStages_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderUnitStages_ProductionStages_ProductionStageId",
                        column: x => x.ProductionStageId,
                        principalTable: "ProductionStages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderUnitCuttingParts_CuttingPartId",
                table: "OrderUnitCuttingParts",
                column: "CuttingPartId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderUnitCuttingParts_OrderId_UnitNumber_CuttingPartId",
                table: "OrderUnitCuttingParts",
                columns: new[] { "OrderId", "UnitNumber", "CuttingPartId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderUnitStages_OrderId_UnitNumber_ProductionStageId",
                table: "OrderUnitStages",
                columns: new[] { "OrderId", "UnitNumber", "ProductionStageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderUnitStages_ProductionStageId",
                table: "OrderUnitStages",
                column: "ProductionStageId");

            migrationBuilder.Sql("""
                WITH RECURSIVE numbers(n) AS (
                    SELECT 1
                    UNION ALL
                    SELECT n + 1 FROM numbers WHERE n < (SELECT COALESCE(MAX(Quantity), 1) FROM Orders)
                )
                INSERT INTO OrderUnitStages (OrderId, UnitNumber, ProductionStageId, Status)
                SELECT s.OrderId, numbers.n, s.ProductionStageId, s.Status
                FROM OrderStages s
                JOIN Orders o ON o.Id = s.OrderId
                JOIN numbers ON numbers.n <= o.Quantity
                WHERE o.Quantity > 1;
                """);

            migrationBuilder.Sql("""
                WITH RECURSIVE numbers(n) AS (
                    SELECT 1
                    UNION ALL
                    SELECT n + 1 FROM numbers WHERE n < (SELECT COALESCE(MAX(Quantity), 1) FROM Orders)
                )
                INSERT INTO OrderUnitCuttingParts (OrderId, UnitNumber, CuttingPartId, Status)
                SELECT p.OrderId, numbers.n, p.CuttingPartId, p.Status
                FROM OrderCuttingParts p
                JOIN Orders o ON o.Id = p.OrderId
                JOIN numbers ON numbers.n <= o.Quantity
                WHERE o.Quantity > 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderUnitCuttingParts");

            migrationBuilder.DropTable(
                name: "OrderUnitStages");
        }
    }
}
