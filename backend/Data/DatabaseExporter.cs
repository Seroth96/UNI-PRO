using System.Data;
using System.Data.Common;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Backend.Data;

public static class DatabaseExporter
{
    public static async Task<byte[]> ExportAsync(AppDbContext db, DateTimeOffset createdAt, CancellationToken ct) =>
        await db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                await db.Database.OpenConnectionAsync(token);
                try
                {
                    await using var transaction = await db.Database.BeginTransactionAsync(await IsolationAsync(db, token), token);
                    var content = await WriteAsync(db, transaction.GetDbTransaction(), createdAt, token);
                    await transaction.CommitAsync(token);
                    return content;
                }
                finally
                {
                    await db.Database.CloseConnectionAsync();
                }
            },
            ct);

    public static object? JsonValue(object value, string dataType) => value switch
    {
        DBNull => null,
        DateTime date when dataType.Equals("date", StringComparison.OrdinalIgnoreCase) =>
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime time => DateTime.SpecifyKind(time, DateTimeKind.Utc),
        TimeSpan time => time.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture),
        _ => value,
    };

    private static async Task<IsolationLevel> IsolationAsync(AppDbContext db, CancellationToken ct)
    {
        if (!db.Database.IsSqlServer())
        {
            return IsolationLevel.Serializable;
        }

        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT snapshot_isolation_state FROM sys.databases WHERE database_id = DB_ID()";
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture) == 1
            ? IsolationLevel.Snapshot
            : IsolationLevel.Serializable;
    }

    private static async Task<byte[]> WriteAsync(AppDbContext db, DbTransaction transaction, DateTimeOffset createdAt, CancellationToken ct)
    {
        var tables = await TableNamesAsync(db, transaction, ct);
        using var buffer = new MemoryStream();
        await using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
        await using (var json = new Utf8JsonWriter(gzip))
        {
            json.WriteStartObject();
            json.WriteNumber("formatVersion", 1);
            json.WriteString("createdAtUtc", createdAt.UtcDateTime);
            json.WriteString("provider", db.Database.ProviderName);
            json.WriteStartObject("tables");
            foreach (var table in tables)
            {
                await WriteTableAsync(db, transaction, json, table, ct);
            }

            json.WriteEndObject();
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    private static async Task<List<string>> TableNamesAsync(AppDbContext db, DbTransaction transaction, CancellationToken ct)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction;
        command.CommandText = db.Database.IsSqlServer()
            ? "SELECT name FROM sys.tables WHERE schema_id = SCHEMA_ID('dbo') AND is_ms_shipped = 0 ORDER BY name"
            : "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        await using var reader = await command.ExecuteReaderAsync(ct);
        List<string> names = [];
        while (await reader.ReadAsync(ct))
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static async Task WriteTableAsync(AppDbContext db, DbTransaction transaction, Utf8JsonWriter json, string table, CancellationToken ct)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT * FROM {(db.Database.IsSqlServer() ? $"[{table}]" : $"\"{table}\"")}";
        await using var reader = await command.ExecuteReaderAsync(ct);

        json.WriteStartArray(table);
        while (await reader.ReadAsync(ct))
        {
            json.WriteStartObject();
            for (var i = 0; i < reader.FieldCount; i++)
            {
                json.WritePropertyName(reader.GetName(i));
                JsonSerializer.Serialize(json, JsonValue(reader.GetValue(i), reader.GetDataTypeName(i)));
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }
}
