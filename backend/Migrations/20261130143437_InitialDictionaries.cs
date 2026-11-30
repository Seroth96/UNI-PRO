using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class InitialDictionaries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CuttingParts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    IsCnc = table.Column<bool>(type: "INTEGER", nullable: false),
                    DisplayOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    ColumnGroup = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuttingParts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FanTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    DisplayOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FanTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductionStages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    DisplayOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionStages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FanTypeParts",
                columns: table => new
                {
                    FanTypeId = table.Column<int>(type: "INTEGER", nullable: false),
                    CuttingPartId = table.Column<int>(type: "INTEGER", nullable: false),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false)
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

            migrationBuilder.InsertData(
                table: "CuttingParts",
                columns: new[] { "Id", "Code", "ColumnGroup", "DisplayOrder", "IsCnc", "Name" },
                values: new object[,]
                {
                    { 1, "Ł", null, 1, true, "Łopatki" },
                    { 2, "TW", null, 2, true, "Tarcza wlotowa" },
                    { 3, "S", "S-TW2", 3, true, "Spirala" },
                    { 4, "TW2", "S-TW2", 4, true, "Tarcza wlotowa druga WPM" },
                    { 5, "TN", null, 5, true, "Tarcza nośna" },
                    { 6, "BN", "BN-PNK", 6, true, "Bok nośny" },
                    { 7, "PNK", "BN-PNK", 7, true, "Płyta nośna korpusu WPM" },
                    { 8, "BW", "BW-PBK", 8, true, "Bok wlotu" },
                    { 9, "PBK", "BW-PBK", 9, true, "Płyta boczna korpusu WPM" },
                    { 10, "Ti", "Ti-Pan", 10, true, "Tarcza izolacyjna" },
                    { 11, "Pan", "Ti-Pan", 11, true, "Panel izolacyjny WPM" },
                    { 12, "Pai", null, 12, true, "Pasek do izolacji" },
                    { 13, "Kszt", null, 13, false, "Kształtka" },
                    { 14, "Rw", null, 14, true, "Ramka wylotowa" },
                    { 15, "Pt", null, 15, false, "Podest tarcza" },
                    { 16, "Pn", "Pn-PNS", 16, false, "Podest płyta pod silnik lub całość z bokami do gięcia" },
                    { 17, "PNS", "Pn-PNS", 17, true, "Płyta nośna silnika WPM" },
                    { 18, "Pb", "Pb-PBS", 18, false, "Podest boki 1 i 2" },
                    { 19, "PBS", "Pb-PBS", 19, true, "Płyta boczna silnika 1 i 2 WPM" },
                    { 20, "KW", "KW-PW", 20, true, "Kołnierz wlotu" },
                    { 21, "PW", "KW-PW", 21, true, "Płyta wlotu WPM" },
                    { 22, "KU", null, 22, true, "Kołnierz ustalający" },
                    { 23, "Tul", null, 23, false, "Tuleja wlotu" },
                    { 24, "Re", null, 24, false, "Pokrywa rewizji" },
                    { 25, "U", null, 25, false, "Uszczelniacz" },
                    { 26, "WS", null, 26, false, "Wspornik" }
                });

            migrationBuilder.InsertData(
                table: "FanTypes",
                columns: new[] { "Id", "Code", "DisplayOrder", "Name" },
                values: new object[,]
                {
                    { 1, "WP", 1, "Wentylator standardowy (jednostronny)" },
                    { 2, "WPM", 2, "Wentylator dwustronny (wariant WPM)" },
                    { 3, "USLUGA", 3, "Usługa" }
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
                name: "IX_ProductionStages_Code",
                table: "ProductionStages",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FanTypeParts");

            migrationBuilder.DropTable(
                name: "ProductionStages");

            migrationBuilder.DropTable(
                name: "CuttingParts");

            migrationBuilder.DropTable(
                name: "FanTypes");
        }
    }
}
