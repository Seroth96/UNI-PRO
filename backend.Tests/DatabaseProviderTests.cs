using System.Net.Http.Json;
using Backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class DatabaseProviderTests
{
    private const string SqlServerConnectionString = "Server=example.invalid;Initial Catalog=unipro;Encrypt=True";

    [Theory]
    [InlineData(null, DatabaseProvider.Sqlite)]
    [InlineData("", DatabaseProvider.Sqlite)]
    [InlineData("Sqlite", DatabaseProvider.Sqlite)]
    [InlineData("sqlserver", DatabaseProvider.SqlServer)]
    public void Provider_is_read_from_configuration(string? value, DatabaseProvider expected) =>
        Assert.Equal(expected, DatabaseSetup.ReadProvider(Configuration(value)));

    [Theory]
    [InlineData("Oracle")]
    [InlineData("1")]
    public void Unknown_provider_stops_startup_and_lists_allowed_values(string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => DatabaseSetup.ReadProvider(Configuration(value)));

        Assert.Contains("Sqlite, SqlServer", error.Message);
    }

    [Fact]
    public void SqlServer_registers_retrying_context_and_blob_backup_without_sqlite_services()
    {
        var services = Register("SqlServer", SqlServerConnectionString);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.IsType<SqlServerAppDbContext>(db);
        Assert.True(db.Database.IsSqlServer());
        Assert.True(db.Database.CreateExecutionStrategy().RetriesOnFailure);
        Assert.IsType<BlobBackupService>(provider.GetRequiredService<IPreMigrationBackup>());
        Assert.DoesNotContain(services, x => x.ServiceType == typeof(SqliteBackupService));
        Assert.DoesNotContain(services, x => x.ImplementationType == typeof(DailyBackupWorker));
    }

    [Fact]
    public void SqlServer_retry_window_covers_serverless_wake_up()
    {
        var services = Register("SqlServer", SqlServerConnectionString);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var strategy = Assert.IsAssignableFrom<ExecutionStrategy>(
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.CreateExecutionStrategy());

        Assert.Equal(6, strategy.MaxRetryCount);
        Assert.Equal(TimeSpan.FromSeconds(30), strategy.MaxRetryDelay);
    }

    [Fact]
    public void Sqlite_keeps_file_backups_and_ignores_blob_backup()
    {
        var services = Register(null, "Data Source=:memory:");
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(typeof(AppDbContext), db.GetType());
        Assert.True(db.Database.IsSqlite());
        Assert.Contains(services, x => x.ImplementationType == typeof(DailyBackupWorker));
        Assert.DoesNotContain(services, x => x.ServiceType == typeof(BlobBackupService));
    }

    [Fact]
    public void Both_migration_sets_match_the_model()
    {
        using var sqlite = new DesignTimeDbContextFactory().CreateDbContext([]);
        using var sqlServer = new SqlServerDesignTimeDbContextFactory().CreateDbContext([]);

        Assert.False(sqlite.Database.HasPendingModelChanges());
        Assert.False(sqlServer.Database.HasPendingModelChanges());
    }

    [Fact]
    public void SqlServer_script_splits_podest_sides_with_unicode_literals()
    {
        using var db = new SqlServerDesignTimeDbContextFactory().CreateDbContext([]);

        var script = db.GetService<IMigrator>().GenerateScript();

        Assert.Contains("N'Płyta boczna silnika 2 WPM'", script);
        Assert.Contains("N'Pb2', N'Podest bok 2'", script);
    }

    private static IConfiguration Configuration(string? provider, string? connectionString = null) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = provider,
                ["ConnectionStrings:Default"] = connectionString,
            })
            .Build();

    private static ServiceCollection Register(string? provider, string connectionString)
    {
        var configuration = Configuration(provider, connectionString);
        ServiceCollection services = [];
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(configuration);
        services.AddDatabase(configuration);
        return services;
    }
}

public class OrderTextLimitTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("modelOrService", 500)]
    [InlineData("company", 300)]
    [InlineData("motorNote", 300)]
    [InlineData("notes", 4000)]
    public async Task Text_over_the_limit_is_rejected_and_text_at_the_limit_is_saved(string field, int limit)
    {
        var client = factory.CreateClientAt(2026, 11, 10);
        var fanTypeId = await client.GetFanTypeId("WP");
        object Body(int length)
        {
            var text = new string('ł', length);
            return OrdersTestSupport.OrderBody(
                fanTypeId,
                model: field == "modelOrService" ? text : "WP",
                company: field == "company" ? text : "KLIENT-A",
                motorNote: field == "motorNote" ? text : null,
                notes: field == "notes" ? text : null);
        }

        await OrdersTestSupport.AssertValidationError(await client.PostAsJsonAsync("/api/orders", Body(limit + 1)), field);
        var created = await client.CreateOrder(Body(limit));
        await OrdersTestSupport.AssertValidationError(await client.PutAsJsonAsync($"/api/orders/{created.Id}", Body(limit + 1)), field);
    }
}
