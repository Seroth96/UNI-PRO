using System.Data.Common;
using System.Text.Json.Serialization;
using Backend.Attendance;
using Backend.Data;
using Backend.Dictionaries;
using Backend.Orders;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default");
EnsureSqliteDirectory(connectionString);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<MonthLock>();
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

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
    var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;
    if (string.IsNullOrWhiteSpace(dataSource) || dataSource == ":memory:" || dataSource.StartsWith("file:"))
    {
        return;
    }

    var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

public record HealthResponse(string Status, bool Database);

public partial class Program;
