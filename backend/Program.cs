using System.Data.Common;
using System.Text.Json.Serialization;
using Backend.AppInfo;
using Backend.Attendance;
using Backend.Auth;
using Backend.Data;
using Backend.Dictionaries;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<MonthLock>();
builder.Services.AddDatabase(builder.Configuration);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await scope.ServiceProvider.GetRequiredService<IPreMigrationBackup>().BackupBeforeMigrationAsync(db);
    await db.Database.MigrateAsync();
}

app.UseEasyAuthHeaderRequirement();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", async (AppDbContext db, CancellationToken ct) =>
    Results.Ok(new HealthResponse("ok", await IsDatabaseReachable(db, ct))));

app.MapAppInfoEndpoints();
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

public record HealthResponse(string Status, bool Database);

public partial class Program;
