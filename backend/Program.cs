using System.Data.Common;
using System.Text.Json.Serialization;
using Backend.Attendance;
using Backend.Auth;
using Backend.Data;
using Backend.Dictionaries;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default");
EnsureSqliteDirectory(connectionString);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<MonthLock>();
builder.Services.Configure<DatabaseBackupOptions>(builder.Configuration.GetSection("DatabaseBackup"));
builder.Services.AddSingleton<SqliteBackupService>();
builder.Services.AddHostedService<DailyBackupWorker>();
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await scope.ServiceProvider.GetRequiredService<SqliteBackupService>().BackupBeforeMigrationAsync(db);
    await db.Database.MigrateAsync();
}

app.UseEasyAuthHeaderRequirement();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", async (AppDbContext db, CancellationToken ct) =>
    Results.Ok(new HealthResponse("ok", await IsDatabaseReachable(db, ct))));

app.MapDictionaryEndpoints();
app.MapOrderEndpoints();
app.MapAttendanceEndpoints();

app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

static async Task<bool> IsDatabaseReachable(AppDbContext db, CancellationToken ct)
{
    try
    {
        await db.Database.OpenConnectionAsync(ct);
        await db.Database.CloseConnectionAsync();
        return true;
    }
    catch (Exception ex) when (ex is DbException or InvalidOperationException)
    {
        return false;
    }
}

static void EnsureSqliteDirectory(string? connectionString)
{
    var directory = Path.GetDirectoryName(SqliteBackupService.FilePath(connectionString));
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

public record HealthResponse(string Status, bool Database);

public partial class Program;
