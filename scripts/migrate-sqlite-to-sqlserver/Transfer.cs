using System.Data;
using System.Reflection;
using System.Text.Json;
using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace SqliteToSqlServer;

public record TableCount(string Table, int Source, int Target)
{
    public bool Matches => Source == Target;
}

public class TransferRefusedException(string message) : Exception(message);

public static class Transfer
{
    private static readonly Type[] DictionaryTypes =
        [typeof(FanType), typeof(CuttingPart), typeof(Material), typeof(ProductionStage), typeof(FanTypePart)];

    public static async Task<IReadOnlyList<TableCount>> RunAsync(string sqlitePath, string connectionString, CancellationToken ct = default)
    {
        if (!File.Exists(sqlitePath))
        {
            throw new TransferRefusedException($"Nie ma pliku {sqlitePath}.");
        }

        var data = await ReadSourceAsync(sqlitePath, ct);

        await using var target = new SqlServerAppDbContext(
            (DbContextOptions<SqlServerAppDbContext>)new DbContextOptionsBuilder<SqlServerAppDbContext>().UseAzureSqlServer(connectionString).Options);
        Preflight(target.Model, data);
        await target.Database.MigrateAsync(ct);
        return await target.Database.CreateExecutionStrategy().ExecuteAsync(token => CopyAsync(target, data, token), ct);
    }

    private static async Task<Dictionary<Type, List<object>>> ReadSourceAsync(string sqlitePath, CancellationToken ct)
    {
        var workDirectory = Directory.CreateTempSubdirectory("unipro-transfer-").FullName;
        try
        {
            var copy = Path.Combine(workDirectory, "source.db");
            File.Copy(sqlitePath, copy);
            if (File.Exists(sqlitePath + "-wal"))
            {
                File.Copy(sqlitePath + "-wal", copy + "-wal");
            }

            await using var source = new AppDbContext(
                new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={copy};Pooling=False").Options);
            string[] known = [.. source.Database.GetMigrations()];
            string[] applied = [.. await source.Database.GetAppliedMigrationsAsync(ct)];
            string[] differences = [.. known.Except(applied), .. applied.Except(known)];
            if (differences.Length > 0)
            {
                throw new TransferRefusedException(
                    $"Wersja bazy SQLite nie zgadza się z wersją skryptu (migracje: {string.Join(", ", differences)}). Uruchom na niej aktualną aplikację albo zaktualizuj repozytorium.");
            }

            return await LoadAllAsync(source, ct);
        }
        finally
        {
            Directory.Delete(workDirectory, recursive: true);
        }
    }

    private static async Task<Dictionary<Type, List<object>>> LoadAllAsync(AppDbContext db, CancellationToken ct)
    {
        Dictionary<Type, List<object>> data = [];
        foreach (var type in db.Model.GetEntityTypes())
        {
            data[type.ClrType] = await Generic<Task<List<object>>>(nameof(LoadAsync), type.ClrType, db, ct);
        }

        return data;
    }

    private static async Task<List<object>> LoadAsync<T>(DbContext db, CancellationToken ct) where T : class =>
        [.. await db.Set<T>().AsNoTracking().ToListAsync(ct)];

    private static Task<int> CountAsync<T>(DbContext db, CancellationToken ct) where T : class =>
        db.Set<T>().CountAsync(ct);

    private static TResult Generic<TResult>(string method, Type entity, DbContext db, CancellationToken ct) =>
        (TResult)typeof(Transfer)
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(entity)
            .Invoke(null, [db, ct])!;

    private static bool IsOutsideFilter(IReadOnlyIndex index, object row) =>
        index.GetFilter() is not null && row is ISoftDeletable { RemovedAt: not null };

    private static void Preflight(IModel model, Dictionary<Type, List<object>> data)
    {
        List<string> problems = [];
        foreach (var type in model.GetEntityTypes())
        {
            var table = type.GetTableName();
            var key = type.FindPrimaryKey()!.Properties;
            var rows = data[type.ClrType];
            string Describe(object row) => string.Join(", ", key.Select(x => $"{x.Name}={Value(x, row)}"));

            foreach (var property in type.GetProperties())
            {
                foreach (var row in rows)
                {
                    var value = Value(property, row);
                    if (value is string text && property.GetMaxLength() is { } max && text.Length > max)
                    {
                        problems.Add($"{table} ({Describe(row)}), kolumna {property.Name}: {text.Length} znaków, limit {max}.");
                    }

                    if (value is decimal number && property.GetPrecision() is { } precision && property.GetScale() is { } scale
                        && (decimal.Round(number, scale) != number || Math.Abs(number) >= (decimal)Math.Pow(10, precision - scale)))
                    {
                        problems.Add($"{table} ({Describe(row)}), kolumna {property.Name}: {number} nie mieści się w decimal({precision},{scale}).");
                    }
                }
            }

            foreach (var index in type.GetIndexes().Where(x => x.IsUnique))
            {
                var duplicates = rows
                    .Where(row => !IsOutsideFilter(index, row))
                    .GroupBy(row => JsonSerializer.Serialize(index.Properties.Select(x =>
                        Value(x, row) is string text ? text.TrimEnd().ToUpperInvariant() : Value(x, row))))
                    .Where(x => x.Count() > 1);
                problems.AddRange(duplicates.Select(group =>
                    $"{table}: wartości różniące się tylko wielkością liter lub spacjami na końcu w unikalnym indeksie ({string.Join("; ", group.Select(Describe))})."));
            }
        }

        if (problems.Count > 0)
        {
            throw new TransferRefusedException(
                $"Dane SQLite nie zmieszczą się w Azure SQL, nic nie zapisano:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
        }
    }

    private static object? Value(IReadOnlyPropertyBase property, object row) => property.PropertyInfo!.GetValue(row);

    private static async Task<IReadOnlyList<TableCount>> CopyAsync(
        SqlServerAppDbContext target,
        Dictionary<Type, List<object>> data,
        CancellationToken ct)
    {
        target.ChangeTracker.Clear();
        await using var transaction = await target.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var ordered = InDependencyOrder(target.Model);

        await EnsureNoBusinessDataAsync(target, ordered, ct);
        await EnsureUntouchedDictionariesAsync(target, ct);

        foreach (var type in ordered.AsEnumerable().Reverse().Where(x => DictionaryTypes.Contains(x.ClrType)))
        {
            var delete = $"DELETE FROM [{type.GetTableName()}]";
            await target.Database.ExecuteSqlRawAsync(delete, ct);
        }

        foreach (var type in ordered.Where(x => data[x.ClrType].Count > 0))
        {
            var table = type.GetTableName();
            var identity = type.FindPrimaryKey()!.Properties is [{ ValueGenerated: ValueGenerated.OnAdd }];
            var identityOn = $"SET IDENTITY_INSERT [{table}] ON";
            var identityOff = $"SET IDENTITY_INSERT [{table}] OFF";
            if (identity)
            {
                await target.Database.ExecuteSqlRawAsync(identityOn, ct);
            }

            target.AddRange(data[type.ClrType]);
            await target.SaveChangesAsync(ct);
            target.ChangeTracker.Clear();

            if (identity)
            {
                await target.Database.ExecuteSqlRawAsync(identityOff, ct);
            }
        }

        List<TableCount> report = [];
        foreach (var type in ordered)
        {
            var count = await Generic<Task<int>>(nameof(CountAsync), type.ClrType, target, ct);
            report.Add(new TableCount(type.GetTableName()!, data[type.ClrType].Count, count));
        }

        if (report.All(x => x.Matches))
        {
            await transaction.CommitAsync(ct);
        }

        return report;
    }

    private static List<IEntityType> InDependencyOrder(IModel model)
    {
        List<IEntityType> ordered = [];

        void Visit(IEntityType type)
        {
            if (ordered.Contains(type))
            {
                return;
            }

            foreach (var foreignKey in type.GetForeignKeys().Where(x => x.PrincipalEntityType != type))
            {
                Visit(foreignKey.PrincipalEntityType);
            }

            ordered.Add(type);
        }

        foreach (var type in model.GetEntityTypes())
        {
            Visit(type);
        }

        return ordered;
    }

    private static async Task EnsureNoBusinessDataAsync(SqlServerAppDbContext target, List<IEntityType> types, CancellationToken ct)
    {
        List<string> occupied = [];
        foreach (var table in types.Where(x => !DictionaryTypes.Contains(x.ClrType)).Select(x => x.GetTableName()))
        {
            var sql = $"SELECT COUNT(*) AS [Value] FROM [{table}] WITH (TABLOCKX, HOLDLOCK)";
            var count = (await target.Database.SqlQueryRaw<int>(sql).ToListAsync(ct))[0];
            if (count > 0)
            {
                occupied.Add($"{table}: {count}");
            }
        }

        if (occupied.Count > 0)
        {
            throw new TransferRefusedException(
                $"Docelowa baza ma już dane ({string.Join(", ", occupied)}). Przenoszenie działa tylko na pustą bazę, nic nie zmieniono.");
        }
    }

    private static async Task EnsureUntouchedDictionariesAsync(SqlServerAppDbContext target, CancellationToken ct)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var fresh = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        await fresh.Database.MigrateAsync(ct);

        foreach (var type in target.Model.GetEntityTypes().Where(x => DictionaryTypes.Contains(x.ClrType)))
        {
            var expected = Fingerprint(type, await Generic<Task<List<object>>>(nameof(LoadAsync), type.ClrType, fresh, ct));
            var actual = Fingerprint(type, await Generic<Task<List<object>>>(nameof(LoadAsync), type.ClrType, target, ct));
            if (!expected.SequenceEqual(actual))
            {
                throw new TransferRefusedException(
                    $"Słownik {type.GetTableName()} w docelowej bazie różni się od świeżego seeda (ktoś go edytował). Utwórz nową, pustą bazę, nic nie zmieniono.");
            }
        }
    }

    public static IReadOnlyList<string> Fingerprint(IEntityType type, IEnumerable<object> rows) =>
        [.. rows
            .Select(row => JsonSerializer.Serialize(type.GetProperties().OrderBy(x => x.Name).Select(x => Comparable(Value(x, row)))))
            .Order(StringComparer.Ordinal)];

    private static object? Comparable(object? value) =>
        value is decimal number ? number / 1.0000000000000000000000000000m : value;
}
