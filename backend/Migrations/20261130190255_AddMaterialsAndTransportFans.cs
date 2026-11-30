using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddMaterialsAndTransportFans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaterialId",
                table: "Orders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "Materials",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    DisplayOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Materials", x => x.Id);
                });

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "Name",
                value: "Wentylator promieniowy");

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 2,
                column: "Name",
                value: "Wentylator promieniowy modułowy do zabudowy");

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 3,
                column: "DisplayOrder",
                value: 4);

            migrationBuilder.InsertData(
                table: "FanTypes",
                columns: new[] { "Id", "Code", "DisplayOrder", "Name" },
                values: new object[] { 4, "WT", 3, "Wentylator transportowy" });

            migrationBuilder.InsertData(
                table: "Materials",
                columns: new[] { "Id", "Code", "DisplayOrder", "IsDefault", "Name" },
                values: new object[,]
                {
                    { 1, "CZ", 1, true, "Stal czarna" },
                    { 2, "304", 2, false, "Stal nierdzewna 304" },
                    { 3, "316", 3, false, "Stal kwasoodporna 316" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_MaterialId",
                table: "Orders",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_Materials_Code",
                table: "Materials",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Materials_MaterialId",
                table: "Orders",
                column: "MaterialId",
                principalTable: "Materials",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Materials_MaterialId",
                table: "Orders");

            migrationBuilder.DropTable(
                name: "Materials");

            migrationBuilder.DropIndex(
                name: "IX_Orders_MaterialId",
                table: "Orders");

            migrationBuilder.DeleteData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DropColumn(
                name: "MaterialId",
                table: "Orders");

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "Name",
                value: "Wentylator standardowy (jednostronny)");

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 2,
                column: "Name",
                value: "Wentylator dwustronny (wariant WPM)");

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 3,
                column: "DisplayOrder",
                value: 3);
        }
    }
}
