using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RemoveStartingEmployeeRates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE [EmployeeRates]
                SET [RemovedAt] = SYSUTCDATETIME()
                WHERE [RemovedAt] IS NULL
                    AND [EffectiveFrom] = '2000-01-01'
                    AND [HourlyRate] = 0
                    AND [HourlyBonusRate] = 2;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
