using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceSoftDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AttendanceEntries_EmployeeId_Date",
                table: "AttendanceEntries");

            migrationBuilder.AddColumn<DateTime>(
                name: "RemovedAt",
                table: "AttendanceEntries",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceEntries_EmployeeId_Date",
                table: "AttendanceEntries",
                columns: new[] { "EmployeeId", "Date" },
                unique: true,
                filter: "\"RemovedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AttendanceEntries_EmployeeId_Date",
                table: "AttendanceEntries");

            migrationBuilder.DropColumn(
                name: "RemovedAt",
                table: "AttendanceEntries");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceEntries_EmployeeId_Date",
                table: "AttendanceEntries",
                columns: new[] { "EmployeeId", "Date" },
                unique: true);
        }
    }
}
