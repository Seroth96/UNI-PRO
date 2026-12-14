using System.IO.Compression;
using System.Text.Json;

namespace RestoreBackup;

public class RestoreRefusedException(string message) : Exception(message);

public sealed class BackupFile
{
    public const string HistoryTable = "__EFMigrationsHistory";

    private BackupFile(DateTimeOffset createdAtUtc, Dictionary<string, JsonElement[]> tables, string[] migrations)
    {
        CreatedAtUtc = createdAtUtc;
        Tables = tables;
        Migrations = migrations;
    }

    public DateTimeOffset CreatedAtUtc { get; }

    public IReadOnlyDictionary<string, JsonElement[]> Tables { get; }

    public IReadOnlyList<string> Migrations { get; }

    public string LastMigration => Migrations[^1];

    public static async Task<BackupFile> ReadAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path))
        {
            throw new RestoreRefusedException("Nie ma pliku kopii pod podaną ścieżką.");
        }

        try
        {
            await using var file = File.OpenRead(path);
            await using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var document = await JsonDocument.ParseAsync(gzip, cancellationToken: ct);
            return Parse(document.RootElement);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or InvalidOperationException
            or KeyNotFoundException or FormatException or ArgumentException)
        {
            throw new RestoreRefusedException("Plik nie jest poprawną kopią json.gz w formacie DatabaseExporter.");
        }
    }

    private static BackupFile Parse(JsonElement root)
    {
        if (root.GetProperty("formatVersion").GetInt32() != 1)
        {
            throw new RestoreRefusedException("Nieobsługiwana wersja formatu kopii (formatVersion).");
        }

        var createdAt = root.GetProperty("createdAtUtc").GetDateTimeOffset();
        Dictionary<string, JsonElement[]> tables = new(StringComparer.OrdinalIgnoreCase);
        foreach (var table in root.GetProperty("tables").EnumerateObject())
        {
            JsonElement[] rows = [.. table.Value.EnumerateArray().Select(x => x.Clone())];
            if (rows.Any(x => x.ValueKind != JsonValueKind.Object))
            {
                throw new FormatException();
            }

            tables.Add(table.Name, rows);
        }

        string[] migrations = tables.TryGetValue(HistoryTable, out var history)
            ? [.. history.Select(x => x.GetProperty("MigrationId").GetString() ?? "").Order(StringComparer.Ordinal)]
            : [];
        if (migrations.Length == 0)
        {
            throw new RestoreRefusedException("Kopia nie zawiera historii migracji (__EFMigrationsHistory).");
        }

        return new BackupFile(createdAt, tables, migrations);
    }
}
