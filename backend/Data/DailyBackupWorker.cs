namespace Backend.Data;

public class DailyBackupWorker(SqliteBackupService backups, TimeProvider clock, ILogger<DailyBackupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        do
        {
            try
            {
                backups.RunDaily();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Nie udało się utworzyć dziennej kopii bazy");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
