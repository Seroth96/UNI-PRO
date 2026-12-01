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

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(directory, "unipro.db")}");
        builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(Clock));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(directory))
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, recursive: true);
        }
    }
}
