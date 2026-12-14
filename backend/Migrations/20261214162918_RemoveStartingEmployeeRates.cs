using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class RemoveStartingEmployeeRates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "EmployeeRates"
                SET "RemovedAt" = strftime('%Y-%m-%d %H:%M:%S', 'now')
                WHERE "RemovedAt" IS NULL
                    AND "EffectiveFrom" = '2000-01-01'
                    AND CAST("HourlyRate" AS REAL) = 0
                    AND CAST("HourlyBonusRate" AS REAL) = 2;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
