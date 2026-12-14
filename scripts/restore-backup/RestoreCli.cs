using Backend.Data;
using Microsoft.Data.SqlClient;

namespace RestoreBackup;

public static class RestoreCli
{
    public const string ConnectionStringVariable = "UNIPRO_RESTORE_SQLSERVER";
    private const string AllowNonStagingFlag = "--allow-non-staging";

    private static readonly TimeSpan[] RetryDelays =
        [.. new[] { 5, 10, 20, 30, 30 }.Select(x => TimeSpan.FromSeconds(x))];

    public static Task<int> Main(string[] args) =>
        RunAsync(args, Environment.GetEnvironmentVariable(ConnectionStringVariable), Console.Out, Console.Error);

    public static async Task<int> RunAsync(
        string[] args,
        string? connectionString,
        TextWriter output,
        TextWriter errors,
        IReadOnlyList<TimeSpan>? retryDelays = null,
        Func<string, SqlServerAppDbContext>? contextFactory = null,
        CancellationToken ct = default)
    {
        string[] paths = [.. args.Where(x => !x.StartsWith("--", StringComparison.Ordinal))];
        var options = args.Except(paths).ToArray();
        if (paths.Length != 1 || options.Any(x => x != AllowNonStagingFlag) || string.IsNullOrWhiteSpace(connectionString))
        {
            errors.WriteLine(
                $"Użycie: <ścieżka kopii .json.gz> [{AllowNonStagingFlag}]. Connection string SQL Server w zmiennej {ConnectionStringVariable}.");
            return 2;
        }

        try
        {
            var backup = await BackupFile.ReadAsync(paths[0], ct);
            await using var db = CreateContext(connectionString, contextFactory ?? Restore.Context);
            Restore.EnsureKnownMigrations(db, backup);
            await ConnectAsync(connectionString, retryDelays ?? RetryDelays, errors, ct);
            var report = await Restore.RunAsync(db, backup, options.Contains(AllowNonStagingFlag), ct);

            output.WriteLine($"Odtworzono kopię: {Path.GetFileName(paths[0])}");
            output.WriteLine($"Utworzona (createdAtUtc): {backup.CreatedAtUtc.UtcDateTime:O}");
            output.WriteLine($"Migracja w kopii: {report.SourceMigration}");
            output.WriteLine($"Migracja po odtworzeniu: {report.FinalMigration}");
            output.WriteLine("Wstawione wiersze:");
            foreach (var table in report.Tables)
            {
                output.WriteLine($"  {table.Table}: {table.Rows}");
            }

            return 0;
        }
        catch (RestoreRefusedException ex)
        {
            errors.WriteLine($"Przerwano: {ex.Message}");
            return 1;
        }
        catch (RestoreFailedException ex)
        {
            errors.WriteLine($"Przerwano na etapie: {ex.Stage}. {Describe(ex.InnerException)}");
            return 1;
        }
        catch (Exception ex)
        {
            errors.WriteLine($"Przerwano. {Describe(ex)}");
            return 1;
        }
    }

    private static SqlServerAppDbContext CreateContext(string connectionString, Func<string, SqlServerAppDbContext> factory)
    {
        try
        {
            _ = new SqlConnectionStringBuilder(connectionString);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or KeyNotFoundException)
        {
            throw new RestoreRefusedException($"Zmienna {ConnectionStringVariable} nie zawiera poprawnego connection stringa.");
        }

        return factory(connectionString);
    }

    private static async Task ConnectAsync(
        string connectionString,
        IReadOnlyList<TimeSpan> delays,
        TextWriter errors,
        CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync(ct);
                return;
            }
            catch (SqlException ex)
            {
                errors.WriteLine($"Próba połączenia {attempt + 1}/{delays.Count + 1} nieudana (błąd SQL {ex.Number}).");
                if (attempt >= delays.Count)
                {
                    throw new RestoreRefusedException("Nie udało się połączyć z bazą docelową.");
                }

                await Task.Delay(delays[attempt], ct);
            }
        }
    }

    private static string Describe(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                return $"Błąd SQL {sql.Number}: {SafeMessage(sql.Number)}";
            }
        }

        return $"Nieoczekiwany błąd ({exception?.GetType().Name}). Szczegóły pominięto, żeby dane nie trafiły do logu.";
    }

    private static string SafeMessage(int number) => number switch
    {
        -2 => "przekroczony czas oczekiwania.",
        229 or 262 or 1088 => "brak uprawnień (wymagany db_owner).",
        515 => "brak wymaganej wartości.",
        547 => "naruszony klucz obcy lub ograniczenie.",
        2601 or 2627 => "powtórzona wartość w unikalnym indeksie.",
        2628 or 8152 => "wartość za długa dla kolumny.",
        4060 or 18456 or 40615 => "brak dostępu do bazy (logowanie lub zapora).",
        40613 => "baza chwilowo niedostępna.",
        _ => "operacja na SQL Server nie powiodła się.",
    };
}
