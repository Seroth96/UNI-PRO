using Backend.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

var app = builder.Build();

app.MapGet("/api/health", async (AppDbContext db, CancellationToken ct) =>
{
    var databaseReachable = await db.Database.CanConnectAsync(ct);
    return Results.Ok(new HealthResponse("ok", databaseReachable));
});

app.Run();

public record HealthResponse(string Status, bool Database);

public partial class Program;
