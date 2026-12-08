using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Backend.Data;

public class BlobBackupService(
    IBackupStore store,
    IServiceScopeFactory scopes,
    IOptions<BlobBackupOptions> options,
    TimeProvider clock,
    ILogger<BlobBackupService> logger) : IPreMigrationBackup
{
    private const string Extension = ".json.gz";

    public bool Enabled => options.Value.Enabled && !string.IsNullOrWhiteSpace(options.Value.ConnectionString);

    public async Task<string?> BackupBeforeMigrationAsync(AppDbContext db)
    {
        if (!(await db.Database.GetAppliedMigrationsAsync()).Any())
        {
            return null;
        }

        string[] pending = [.. await db.Database.GetPendingMigrationsAsync()];
        if (pending.Length == 0)
        {
            return null;
        }

        if (!Enabled)
        {
            logger.LogWarning(
                "Migracja bazy BEZ kopii w Blob (BlobBackup wyłączony lub bez ConnectionString): {Migrations}",
                string.Join(", ", pending));
            return null;
        }

        var name = BackupRetention.PreMigrationName(MonthBoundary.Now(clock), pending[0], Extension);
        await UploadAsync(db, name, CancellationToken.None);
        logger.LogInformation(
            "Wdrażane migracje: {Migrations}. Snapshot przed migracją: {Snapshot}",
            string.Join(", ", pending),
            name);
        return name;
    }

    public async Task RunDailyAsync(CancellationToken ct)
    {
        if (!Enabled)
        {
            return;
        }

        var today = DateOnly.FromDateTime(MonthBoundary.Now(clock));
        var name = BackupRetention.DailyName(today, Extension);
        var existing = await store.ListAsync(BackupRetention.DailyPrefix, ct);
        if (!existing.Contains(name))
        {
            await using var scope = scopes.CreateAsyncScope();
            await UploadAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), name, ct);
        }

        foreach (var expired in BackupRetention.Expired(existing, Extension, today, options.Value.DailyRetentionDays))
        {
            await store.DeleteAsync(expired, ct);
            logger.LogInformation("Usunięto starą kopię dzienną: {Name}", expired);
        }
    }

    private async Task UploadAsync(AppDbContext db, string name, CancellationToken ct)
    {
        using var content = new MemoryStream(await DatabaseExporter.ExportAsync(db, clock.GetUtcNow(), ct));
        await store.UploadAsync(name, content, ct);
        logger.LogInformation("Wysłano kopię bazy do Blob: {Name}", name);
    }
}
