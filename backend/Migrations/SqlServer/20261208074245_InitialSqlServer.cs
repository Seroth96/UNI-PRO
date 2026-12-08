using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Backend.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class InitialSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CuttingParts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    IsCnc = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    ColumnGroup = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    RemovedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuttingParts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Employees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirstName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    RemovedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Employees", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FanTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    RemovedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FanTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Materials",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    RemovedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Materials", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductionStages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionStages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Hours = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    StartTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    EndTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceEntries_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FanTypeParts",
                columns: table => new
                {
                    FanTypeId = table.Column<int>(type: "int", nullable: false),
                    CuttingPartId = table.Column<int>(type: "int", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FanTypeParts", x => new { x.FanTypeId, x.CuttingPartId });
                    table.ForeignKey(
                        name: "FK_FanTypeParts_CuttingParts_CuttingPartId",
                        column: x => x.CuttingPartId,
                        principalTable: "CuttingParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FanTypeParts_FanTypes_FanTypeId",
                        column: x => x.FanTypeId,
                        principalTable: "FanTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Orders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderNumber = table.Column<int>(type: "int", nullable: false),
                    ModelOrService = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    FanTypeId = table.Column<int>(type: "int", nullable: false),
                    MaterialId = table.Column<int>(type: "int", nullable: false),
                    Company = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    Deadline = table.Column<DateOnly>(type: "date", nullable: false),
                    IsUrgent = table.Column<bool>(type: "bit", nullable: false),
                    MotorNote = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ProductionMonth = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    NumberedMonth = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReadyToShipAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ShippedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RemovedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Orders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Orders_FanTypes_FanTypeId",
                        column: x => x.FanTypeId,
                        principalTable: "FanTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Orders_Materials_MaterialId",
                        column: x => x.MaterialId,
                        principalTable: "Materials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderCuttingParts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    CuttingPartId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderCuttingParts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderCuttingParts_CuttingParts_CuttingPartId",
                        column: x => x.CuttingPartId,
                        principalTable: "CuttingParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderCuttingParts_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrderNumberHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderNumberHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderNumberHistory_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrderStages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    ProductionStageId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderStages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderStages_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderStages_ProductionStages_ProductionStageId",
                        column: x => x.ProductionStageId,
                        principalTable: "ProductionStages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderUnitCuttingParts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    UnitNumber = table.Column<int>(type: "int", nullable: false),
                    CuttingPartId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RemovedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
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
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    UnitNumber = table.Column<int>(type: "int", nullable: false),
                    ProductionStageId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RemovedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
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

            migrationBuilder.InsertData(
                table: "CuttingParts",
                columns: new[] { "Id", "Code", "ColumnGroup", "DisplayOrder", "IsCnc", "Name", "RemovedAt" },
                values: new object[,]
                {
                    { 1, "Ł", null, 1, true, "Łopatki", null },
                    { 2, "TW", null, 2, true, "Tarcza wlotowa", null },
                    { 3, "S", "S-TW2", 3, true, "Spirala", null },
                    { 4, "TW2", "S-TW2", 4, true, "Tarcza wlotowa druga WPM", null },
                    { 5, "TN", null, 5, true, "Tarcza nośna", null },
                    { 6, "BN", "BN-PNK", 6, true, "Bok nośny", null },
                    { 7, "PNK", "BN-PNK", 7, true, "Płyta nośna korpusu WPM", null },
                    { 8, "BW", "BW-PBK", 8, true, "Bok wlotu", null },
                    { 9, "PBK", "BW-PBK", 9, true, "Płyta boczna korpusu WPM", null },
                    { 10, "Ti", "Ti-Pan", 10, true, "Tarcza izolacyjna", null },
                    { 11, "Pan", "Ti-Pan", 11, true, "Panel izolacyjny WPM", null },
                    { 12, "Pai", null, 12, true, "Pasek do izolacji", null },
                    { 13, "Kszt", null, 13, false, "Kształtka", null },
                    { 14, "Rw", null, 14, true, "Ramka wylotowa", null },
                    { 15, "Pt", null, 15, false, "Podest tarcza", null },
                    { 16, "Pn", "Pn-PNS", 16, false, "Podest płyta pod silnik lub całość z bokami do gięcia", null },
                    { 17, "PNS", "Pn-PNS", 17, true, "Płyta nośna silnika WPM", null },
                    { 18, "Pb", "Pb-PBS", 18, false, "Podest boki 1 i 2", null },
                    { 19, "PBS", "Pb-PBS", 19, true, "Płyta boczna silnika 1 i 2 WPM", null },
                    { 20, "KW", "KW-PW", 20, true, "Kołnierz wlotu", null },
                    { 21, "PW", "KW-PW", 21, true, "Płyta wlotu WPM", null },
                    { 22, "KU", null, 22, true, "Kołnierz ustalający", null },
                    { 23, "Tul", null, 23, false, "Tuleja wlotu", null },
                    { 24, "Re", null, 24, false, "Pokrywa rewizji", null },
                    { 25, "U", null, 25, false, "Uszczelniacz", null },
                    { 26, "WS", null, 26, false, "Wspornik", null }
                });

            migrationBuilder.InsertData(
                table: "FanTypes",
                columns: new[] { "Id", "Code", "DisplayOrder", "Name", "RemovedAt" },
                values: new object[,]
                {
                    { 1, "WP", 1, "Wentylator promieniowy", null },
                    { 2, "WPM", 2, "Wentylator promieniowy modułowy do zabudowy", null },
                    { 3, "USLUGA", 4, "Usługa", null },
                    { 4, "WT", 3, "Wentylator transportowy", null }
                });

            migrationBuilder.InsertData(
                table: "Materials",
                columns: new[] { "Id", "Code", "DisplayOrder", "IsDefault", "Name", "RemovedAt" },
                values: new object[,]
                {
                    { 1, "CZ", 1, true, "Stal czarna", null },
                    { 2, "304", 2, false, "Stal nierdzewna 304", null },
                    { 3, "316", 3, false, "Stal kwasoodporna 316", null }
                });

            migrationBuilder.InsertData(
                table: "ProductionStages",
                columns: new[] { "Id", "Code", "DisplayOrder", "Name" },
                values: new object[,]
                {
                    { 1, "W", 1, "Wycinanie / kompletacja detali CNC" },
                    { 2, "Pst", 2, "Piasta, taper" },
                    { 3, "Sp", 3, "Spawanie zakończone" },
                    { 4, "Mal/Śr", 4, "Malowanie / śrutowanie zakończone" },
                    { 5, "Wy", 5, "Proces wyważania wirnika" },
                    { 6, "Sil", 6, "Silnik gotowy" },
                    { 7, "M", 7, "Montaż końcowy z silnikiem i sprawdzenie" },
                    { 8, "GOT", 8, "Gotowe (zakończone / gotowe do wysyłki)" }
                });

            migrationBuilder.InsertData(
                table: "FanTypeParts",
                columns: new[] { "CuttingPartId", "FanTypeId", "IsDefault" },
                values: new object[,]
                {
                    { 1, 1, true },
                    { 2, 1, true },
                    { 3, 1, true },
                    { 5, 1, true },
                    { 6, 1, true },
                    { 8, 1, true },
                    { 10, 1, true },
                    { 12, 1, true },
                    { 13, 1, true },
                    { 14, 1, true },
                    { 15, 1, true },
                    { 16, 1, true },
                    { 18, 1, true },
                    { 20, 1, true },
                    { 22, 1, true },
                    { 23, 1, true },
                    { 24, 1, true },
                    { 25, 1, true },
                    { 26, 1, true },
                    { 1, 2, true },
                    { 2, 2, true },
                    { 4, 2, true },
                    { 5, 2, true },
                    { 7, 2, true },
                    { 9, 2, true },
                    { 11, 2, true },
                    { 12, 2, true },
                    { 13, 2, true },
                    { 14, 2, true },
                    { 15, 2, true },
                    { 17, 2, true },
                    { 19, 2, true },
                    { 21, 2, true },
                    { 22, 2, true },
                    { 23, 2, true },
                    { 24, 2, true },
                    { 25, 2, true },
                    { 26, 2, true }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceEntries_EmployeeId_Date",
                table: "AttendanceEntries",
                columns: new[] { "EmployeeId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CuttingParts_Code",
                table: "CuttingParts",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FanTypeParts_CuttingPartId",
                table: "FanTypeParts",
                column: "CuttingPartId");

            migrationBuilder.CreateIndex(
                name: "IX_FanTypes_Code",
                table: "FanTypes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Materials_Code",
                table: "Materials",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderCuttingParts_CuttingPartId",
                table: "OrderCuttingParts",
                column: "CuttingPartId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderCuttingParts_OrderId_CuttingPartId",
                table: "OrderCuttingParts",
                columns: new[] { "OrderId", "CuttingPartId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderNumberHistory_OrderId_Month",
                table: "OrderNumberHistory",
                columns: new[] { "OrderId", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_FanTypeId",
                table: "Orders",
                column: "FanTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_MaterialId",
                table: "Orders",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_NumberedMonth_OrderNumber",
                table: "Orders",
                columns: new[] { "NumberedMonth", "OrderNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_ProductionMonth_OrderNumber",
                table: "Orders",
                columns: new[] { "ProductionMonth", "OrderNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderStages_OrderId_ProductionStageId",
                table: "OrderStages",
                columns: new[] { "OrderId", "ProductionStageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderStages_ProductionStageId",
                table: "OrderStages",
                column: "ProductionStageId");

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

            migrationBuilder.CreateIndex(
                name: "IX_ProductionStages_Code",
                table: "ProductionStages",
                column: "Code",
                unique: true);

            SplitPodestSide(migrationBuilder, "Pb", "Podest boki 1 i 2", "Pb1", "Podest bok 1", "Pb2", "Podest bok 2");
            SplitPodestSide(migrationBuilder, "PBS", "Płyta boczna silnika 1 i 2 WPM", "PBS1", "Płyta boczna silnika 1 WPM", "PBS2", "Płyta boczna silnika 2 WPM");
        }

        private static void SplitPodestSide(MigrationBuilder migrationBuilder, string code, string oldName, string firstCode, string firstName, string secondCode, string secondName)
        {
            var original = $"(SELECT Id FROM CuttingParts WHERE Code = N'{code}' AND Name = N'{oldName}')";
            var second = $"(SELECT Id FROM CuttingParts WHERE Code = N'{secondCode}' AND ColumnGroup = N'{code}')";

            migrationBuilder.Sql($"UPDATE CuttingParts SET DisplayOrder = DisplayOrder + 1 WHERE DisplayOrder > (SELECT DisplayOrder FROM CuttingParts WHERE Id = {original})");
            migrationBuilder.Sql(
                $"INSERT INTO CuttingParts (Code, Name, IsCnc, DisplayOrder, ColumnGroup) " +
                $"SELECT N'{secondCode}', N'{secondName}', IsCnc, DisplayOrder + 1, N'{code}' FROM CuttingParts WHERE Id = {original}");
            migrationBuilder.Sql(
                $"INSERT INTO FanTypeParts (FanTypeId, CuttingPartId, IsDefault) " +
                $"SELECT FanTypeId, {second}, IsDefault FROM FanTypeParts WHERE CuttingPartId = {original}");
            migrationBuilder.Sql($"UPDATE CuttingParts SET Code = N'{firstCode}', Name = N'{firstName}', ColumnGroup = N'{code}' WHERE Id = {original}");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceEntries");

            migrationBuilder.DropTable(
                name: "FanTypeParts");

            migrationBuilder.DropTable(
                name: "OrderCuttingParts");

            migrationBuilder.DropTable(
                name: "OrderNumberHistory");

            migrationBuilder.DropTable(
                name: "OrderStages");

            migrationBuilder.DropTable(
                name: "OrderUnitCuttingParts");

            migrationBuilder.DropTable(
                name: "OrderUnitStages");

            migrationBuilder.DropTable(
                name: "Employees");

            migrationBuilder.DropTable(
                name: "CuttingParts");

            migrationBuilder.DropTable(
                name: "Orders");

            migrationBuilder.DropTable(
                name: "ProductionStages");

            migrationBuilder.DropTable(
                name: "FanTypes");

            migrationBuilder.DropTable(
                name: "Materials");
        }
    }
}
