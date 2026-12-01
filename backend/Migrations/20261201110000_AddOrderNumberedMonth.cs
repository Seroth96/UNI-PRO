using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderNumberedMonth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NumberedMonth",
                table: "Orders",
                type: "TEXT",
                maxLength: 7,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("UPDATE Orders SET NumberedMonth = ProductionMonth");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_NumberedMonth_OrderNumber",
                table: "Orders",
                columns: new[] { "NumberedMonth", "OrderNumber" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_NumberedMonth_OrderNumber",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "NumberedMonth",
                table: "Orders");
        }
    }
}
