using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddSoftDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RemovedAt",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RemovedAt",
                table: "Materials",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RemovedAt",
                table: "FanTypes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RemovedAt",
                table: "CuttingParts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 1,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 2,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 3,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 4,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 5,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 6,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 7,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 8,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 9,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 10,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 11,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 12,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 13,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 14,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 15,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 16,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 17,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 18,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 19,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 20,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 21,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 22,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 23,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 24,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 25,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "CuttingParts",
                keyColumn: "Id",
                keyValue: 26,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 2,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 3,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FanTypes",
                keyColumn: "Id",
                keyValue: 4,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "Materials",
                keyColumn: "Id",
                keyValue: 1,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "Materials",
                keyColumn: "Id",
                keyValue: 2,
                column: "RemovedAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "Materials",
                keyColumn: "Id",
                keyValue: 3,
                column: "RemovedAt",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RemovedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RemovedAt",
                table: "Materials");

            migrationBuilder.DropColumn(
                name: "RemovedAt",
                table: "FanTypes");

            migrationBuilder.DropColumn(
                name: "RemovedAt",
                table: "CuttingParts");
        }
    }
}
