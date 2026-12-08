namespace Backend.Data;

public class BlobBackupWorker(BlobBackupService backups, TimeProvider clock, ILogger<BlobBackupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!backups.Enabled)
        {
            logger.LogWarning("Kopie w Azure Blob są wyłączone (BlobBackup:Enabled i BlobBackup:ConnectionString)");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        do
        {
            try
            {
                await backups.RunDailyAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Nie udało się utworzyć dziennej kopii bazy w Blob");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
