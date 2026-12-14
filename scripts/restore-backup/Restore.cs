using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Backend.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace RestoreBackup;

public record RestoredTable(string Table, int Rows);

public record RestoreReport(string SourceMigration, string FinalMigration, IReadOnlyList<RestoredTable> Tables);

public class RestoreFailedException(string stage, Exception inner) : Exception(stage, inner)
{
    public string Stage { get; } = stage;
}

public static class Restore
{
    private const string StagingSuffix = "-staging";
    private const int MaxRowsPerInsert = 500;
    private const int MaxParametersPerInsert = 2000;

    private const string DropSchemaSql = """
        DECLARE @sql nvarchar(max) = N'';
        SELECT @sql += N'ALTER TABLE [dbo].' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(f.name) + N';'
        FROM sys.foreign_keys f
        JOIN sys.tables t ON t.object_id = f.parent_object_id
        WHERE t.schema_id = SCHEMA_ID('dbo');
        EXEC sys.sp_executesql @sql;
        SET @sql = N'';
        SELECT @sql += N'DROP TABLE [dbo].' + QUOTENAME(name) + N';'
        FROM sys.tables
        WHERE schema_id = SCHEMA_ID('dbo') AND is_ms_shipped = 0;
        EXEC sys.sp_executesql @sql;
        """;

    private const string ColumnsSql = """
        SELECT t.name, c.name, TYPE_NAME(c.system_type_id), c.precision, c.scale, c.is_identity
        FROM sys.tables t
        JOIN sys.columns c ON c.object_id = t.object_id
        WHERE t.schema_id = SCHEMA_ID('dbo') AND t.is_ms_shipped = 0 AND c.is_computed = 0
        ORDER BY t.name, c.column_id
        """;

    private sealed record Column(string Name, string Type, byte Precision, byte Scale, bool Identity);

    private sealed record Table(string Name, List<Column> Columns)
    {
        public string Quoted => Quote(Name);
    }

    public static SqlServerAppDbContext Context(string connectionString) =>
        new((DbContextOptions<SqlServerAppDbContext>)new DbContextOptionsBuilder<SqlServerAppDbContext>()
            .UseAzureSqlServer(connectionString)
            .Options);

    public static void EnsureKnownMigrations(DbContext db, BackupFile backup)
    {
        if (backup.Migrations.Except(db.Database.GetMigrations(), StringComparer.Ordinal).Any())
        {
            throw new RestoreRefusedException(
                "Kopia zawiera migracje nieznane temu kodowi (kopia z nowszej wersji aplikacji albo z innej bazy). Nic nie zmieniono.");
        }
    }

    public static async Task<RestoreReport> RunAsync(
        SqlServerAppDbContext db,
        BackupFile backup,
        bool allowNonStaging,
        CancellationToken ct)
    {
        var stage = "sprawdzanie bazy docelowej";
        try
        {
            if (!allowNonStaging && !await IsStagingAsync(db, ct))
            {
                throw new RestoreRefusedException(
                    $"Nazwa bazy docelowej nie kończy się na '{StagingSuffix}'. Nic nie zmieniono. Odtwarzanie awaryjne wymaga flagi --allow-non-staging.");
            }

            stage = "czyszczenie schematu";
            await db.Database.ExecuteSqlRawAsync(DropSchemaSql, ct);

            stage = "migracja do wersji kopii";
            await db.GetService<IMigrator>().MigrateAsync(backup.LastMigration, ct);

            stage = "wstawianie danych";
            var restored = await db.Database.CreateExecutionStrategy().ExecuteAsync(
                token => CopyAsync(db, backup, x => stage = x, token),
                ct);

            stage = "nakładanie nowszych migracji";
            await db.Database.MigrateAsync(ct);
            var final = (await db.Database.GetAppliedMigrationsAsync(ct)).Last();

            return new RestoreReport(backup.LastMigration, final, restored);
        }
        catch (Exception ex) when (ex is not RestoreRefusedException)
        {
            throw new RestoreFailedException(stage, ex);
        }
    }

    private static async Task<bool> IsStagingAsync(DbContext db, CancellationToken ct)
    {
        var name = (await db.Database.SqlQueryRaw<string>("SELECT DB_NAME() AS [Value]").ToListAsync(ct))[0];
        return name.EndsWith(StagingSuffix, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<List<RestoredTable>> CopyAsync(
        SqlServerAppDbContext db,
        BackupFile backup,
        Action<string> stage,
        CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var connection = (SqlConnection)db.Database.GetDbConnection();
            var sqlTransaction = (SqlTransaction)transaction.GetDbTransaction();

            var tables = await TablesAsync(connection, sqlTransaction, ct);
            var data = tables.Where(x => x.Name != BackupFile.HistoryTable).ToList();
            EnsureSameTables(data, backup);

            foreach (var table in tables)
            {
                await ExecuteAsync(connection, sqlTransaction, $"ALTER TABLE {table.Quoted} NOCHECK CONSTRAINT ALL", ct);
            }

            foreach (var table in data)
            {
                stage($"czyszczenie tabeli {table.Name}");
                await ExecuteAsync(connection, sqlTransaction, $"DELETE FROM {table.Quoted}", ct);
            }

            List<RestoredTable> restored = [];
            foreach (var table in data)
            {
                stage($"wstawianie do tabeli {table.Name}");
                var rows = backup.Tables[table.Name];
                await InsertAsync(connection, sqlTransaction, table, rows, ct);
                restored.Add(new RestoredTable(table.Name, rows.Length));
            }

            foreach (var table in tables)
            {
                stage($"weryfikacja kluczy obcych w tabeli {table.Name}");
                await ExecuteAsync(connection, sqlTransaction, $"ALTER TABLE {table.Quoted} WITH CHECK CHECK CONSTRAINT ALL", ct);
            }

            stage("zatwierdzanie transakcji");
            await transaction.CommitAsync(ct);
            return restored;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static async Task<List<Table>> TablesAsync(SqlConnection connection, SqlTransaction transaction, CancellationToken ct)
    {
        await using var command = new SqlCommand(ColumnsSql, connection, transaction);
        await using var reader = await command.ExecuteReaderAsync(ct);
        List<Table> tables = [];
        while (await reader.ReadAsync(ct))
        {
            var name = reader.GetString(0);
            if (tables.Count == 0 || tables[^1].Name != name)
            {
                tables.Add(new Table(name, []));
            }

            tables[^1].Columns.Add(new Column(
                reader.GetString(1),
                reader.GetString(2),
                reader.GetByte(3),
                reader.GetByte(4),
                reader.GetBoolean(5)));
        }

        return tables;
    }

    private static void EnsureSameTables(List<Table> tables, BackupFile backup)
    {
        var missing = tables.Where(x => !backup.Tables.ContainsKey(x.Name)).Select(x => x.Name).ToList();
        if (missing.Count > 0)
        {
            throw new RestoreRefusedException($"W kopii brakuje tabel: {string.Join(", ", missing)}. Danych nie wstawiono.");
        }

        if (backup.Tables.Count != tables.Count + 1)
        {
            throw new RestoreRefusedException("Kopia zawiera tabele, których nie ma w schemacie jej migracji. Danych nie wstawiono.");
        }

        foreach (var table in tables)
        {
            var expected = table.Columns.Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
            if (backup.Tables[table.Name].Any(row => !expected.SetEquals(row.EnumerateObject().Select(x => x.Name))))
            {
                throw new RestoreRefusedException($"Kolumny w kopii nie zgadzają się ze schematem tabeli {table.Name}. Danych nie wstawiono.");
            }
        }
    }

    private static async Task InsertAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Table table,
        JsonElement[] rows,
        CancellationToken ct)
    {
        if (rows.Length == 0)
        {
            return;
        }

        var identity = table.Columns.Any(x => x.Identity);
        if (identity)
        {
            await ExecuteAsync(connection, transaction, $"SET IDENTITY_INSERT {table.Quoted} ON", ct);
        }

        var columns = string.Join(", ", table.Columns.Select(x => Quote(x.Name)));
        foreach (var chunk in rows.Chunk(Math.Min(MaxRowsPerInsert, MaxParametersPerInsert / table.Columns.Count)))
        {
            await using var command = new SqlCommand { Connection = connection, Transaction = transaction };
            var sql = new StringBuilder($"INSERT INTO {table.Quoted} ({columns}) VALUES ");
            for (var row = 0; row < chunk.Length; row++)
            {
                sql.Append(row == 0 ? "(" : ", (");
                for (var i = 0; i < table.Columns.Count; i++)
                {
                    var parameter = Parameter($"@p{row}_{i}", table, table.Columns[i], chunk[row].GetProperty(table.Columns[i].Name));
                    command.Parameters.Add(parameter);
                    sql.Append(i == 0 ? "" : ", ").Append(parameter.ParameterName);
                }

                sql.Append(')');
            }

            command.CommandText = sql.ToString();
            await command.ExecuteNonQueryAsync(ct);
        }

        if (identity)
        {
            await ExecuteAsync(connection, transaction, $"SET IDENTITY_INSERT {table.Quoted} OFF", ct);
        }
    }

    private static SqlParameter Parameter(string name, Table table, Column column, JsonElement value)
    {
        var parameter = new SqlParameter { ParameterName = name };
        var isNull = value.ValueKind == JsonValueKind.Null;
        try
        {
            switch (column.Type)
            {
                case "int":
                    parameter.SqlDbType = SqlDbType.Int;
                    parameter.Value = isNull ? DBNull.Value : value.GetInt32();
                    break;
                case "bigint":
                    parameter.SqlDbType = SqlDbType.BigInt;
                    parameter.Value = isNull ? DBNull.Value : value.GetInt64();
                    break;
                case "bit":
                    parameter.SqlDbType = SqlDbType.Bit;
                    parameter.Value = isNull ? DBNull.Value : value.GetBoolean();
                    break;
                case "decimal":
                    parameter.SqlDbType = SqlDbType.Decimal;
                    parameter.Precision = column.Precision;
                    parameter.Scale = column.Scale;
                    parameter.Value = isNull ? DBNull.Value : value.GetDecimal();
                    break;
                case "nvarchar":
                    parameter.SqlDbType = SqlDbType.NVarChar;
                    parameter.Size = -1;
                    parameter.Value = isNull ? DBNull.Value : value.GetString();
                    break;
                case "datetime2":
                    parameter.SqlDbType = SqlDbType.DateTime2;
                    parameter.Scale = column.Scale;
                    parameter.Value = isNull ? DBNull.Value : value.GetDateTimeOffset().UtcDateTime;
                    break;
                case "datetimeoffset":
                    parameter.SqlDbType = SqlDbType.DateTimeOffset;
                    parameter.Scale = column.Scale;
                    parameter.Value = isNull ? DBNull.Value : value.GetDateTimeOffset();
                    break;
                case "date":
                    parameter.SqlDbType = SqlDbType.Date;
                    parameter.Value = isNull
                        ? DBNull.Value
                        : DateTime.ParseExact(value.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    break;
                case "time":
                    parameter.SqlDbType = SqlDbType.Time;
                    parameter.Scale = column.Scale;
                    parameter.Value = isNull
                        ? DBNull.Value
                        : TimeSpan.ParseExact(value.GetString()!, @"hh\:mm\:ss", CultureInfo.InvariantCulture);
                    break;
                default:
                    throw new RestoreRefusedException(
                        $"Nieobsługiwany typ kolumny {table.Name}.{column.Name} ({column.Type}). Uzupełnij scripts/restore-backup.");
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            throw new RestoreRefusedException($"Wartość w kopii nie pasuje do typu kolumny {table.Name}.{column.Name}. Danych nie wstawiono.");
        }

        return parameter;
    }

    private static async Task ExecuteAsync(SqlConnection connection, SqlTransaction transaction, string sql, CancellationToken ct)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static string Quote(string name) => $"[{name.Replace("]", "]]")}]";
}
