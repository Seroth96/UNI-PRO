using Backend.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests;

internal static class SqlServerTestSupport
{
    public static string? Server => Environment.GetEnvironmentVariable("UNIPRO_TEST_SQLSERVER");

    public static bool UseForApi => Server is not null && Environment.GetEnvironmentVariable("UNIPRO_TEST_PROVIDER") == "SqlServer";

    public static string NewDatabase() =>
        new SqlConnectionStringBuilder(Server) { InitialCatalog = $"unipro_test_{Guid.NewGuid():N}" }.ConnectionString;

    public static SqlServerAppDbContext Context(string connectionString) =>
        new((DbContextOptions<SqlServerAppDbContext>)new DbContextOptionsBuilder<SqlServerAppDbContext>().UseAzureSqlServer(connectionString).Options);

    public static void Drop(string connectionString)
    {
        using var db = Context(connectionString);
        db.Database.EnsureDeleted();
    }
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (SqlServerTestSupport.Server is null)
        {
            Skip = "Wymaga zmiennej UNIPRO_TEST_SQLSERVER z testowym SQL Server.";
        }
    }
}

public sealed class SqlServerTheoryAttribute : TheoryAttribute
{
    public SqlServerTheoryAttribute()
    {
        if (SqlServerTestSupport.Server is null)
        {
            Skip = "Wymaga zmiennej UNIPRO_TEST_SQLSERVER z testowym SQL Server.";
        }
    }
}
