using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class TestClock : TimeProvider
{
    private DateTimeOffset? fixedNow;

    public void Set(int year, int month, int day) => fixedNow = new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero);

    public void Reset() => fixedNow = null;

    public override DateTimeOffset GetUtcNow() => fixedNow ?? base.GetUtcNow();
}

public class LockedMonthsApiFactory : ApiFactory
{
    protected override int EditableMonthsBack => 2;
}

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private string? sqlServerDatabase;

    public TestClock Clock { get; } = new();

    public string DatabasePath => Path.Combine(directory, "unipro.db");

    protected virtual int EditableMonthsBack => 1200;

    protected virtual string? SqlServerConnectionString =>
        SqlServerTestSupport.UseForApi ? SqlServerTestSupport.NewDatabase() : null;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        sqlServerDatabase ??= SqlServerConnectionString;
        if (sqlServerDatabase is not null)
        {
            builder.UseSetting("Database:Provider", "SqlServer");
        }

        builder.UseSetting("ConnectionStrings:Default", sqlServerDatabase ?? $"Data Source={DatabasePath}");
        builder.UseSetting("Orders:EditableMonthsBack", EditableMonthsBack.ToString());
        builder.UseSetting("DatabaseBackup:Enabled", "false");
        builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(Clock));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }

        if (sqlServerDatabase is not null)
        {
            SqlServerTestSupport.Drop(sqlServerDatabase);
        }

        if (Directory.Exists(directory))
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, recursive: true);
        }
    }
}
