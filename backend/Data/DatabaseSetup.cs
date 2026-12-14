using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public enum DatabaseProvider
{
    Sqlite,
    SqlServer,
}

public interface IPreMigrationBackup
{
    Task<string?> BackupBeforeMigrationAsync(AppDbContext db);
}

public static class DatabaseSetup
{
    public static DatabaseProvider ReadProvider(IConfiguration configuration)
    {
        var value = configuration["Database:Provider"];
        if (string.IsNullOrWhiteSpace(value))
        {
            return DatabaseProvider.Sqlite;
        }

        foreach (var provider in Enum.GetValues<DatabaseProvider>())
        {
            if (string.Equals(provider.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return provider;
            }
        }

        throw new InvalidOperationException(
            $"Nieznana wartość Database:Provider: '{value}'. Dozwolone: {string.Join(", ", Enum.GetNames<DatabaseProvider>())}.");
    }

    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (ReadProvider(configuration) == DatabaseProvider.SqlServer)
        {
            services.Configure<BlobBackupOptions>(configuration.GetSection("BlobBackup"));
            services.AddSingleton<IBackupStore, AzureBlobBackupStore>();
            services.AddSingleton<BlobBackupService>();
            services.AddSingleton<IPreMigrationBackup>(x => x.GetRequiredService<BlobBackupService>());
            services.AddHostedService<BlobBackupWorker>();
            services.AddDbContext<AppDbContext, SqlServerAppDbContext>(options => options.UseAzureSqlServer(connectionString));
        }
        else
        {
            EnsureSqliteDirectory(connectionString);
            services.Configure<DatabaseBackupOptions>(configuration.GetSection("DatabaseBackup"));
            services.AddSingleton<SqliteBackupService>();
            services.AddSingleton<IPreMigrationBackup>(x => x.GetRequiredService<SqliteBackupService>());
            services.AddHostedService<DailyBackupWorker>();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
        }

        return services;
    }

    public static DbContextOptionsBuilder UseAzureSqlServer(this DbContextOptionsBuilder options, string? connectionString) =>
        options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(
            maxRetryCount: 6,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorNumbersToAdd: null));

    private static void EnsureSqliteDirectory(string? connectionString)
    {
        var directory = Path.GetDirectoryName(SqliteBackupService.FilePath(connectionString));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
