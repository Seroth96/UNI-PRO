namespace SqliteToSqlServer;

public static class TransferCli
{
    private const string ConnectionStringVariable = "UNIPRO_SQLSERVER";

    public static async Task<int> Main(string[] args)
    {
        var connectionString = args.Length > 1 ? args[1] : Environment.GetEnvironmentVariable(ConnectionStringVariable);
        if (args.Length is < 1 or > 2 || string.IsNullOrWhiteSpace(connectionString))
        {
            Console.Error.WriteLine(
                $"Użycie: <ścieżka unipro.db> [connection string Azure SQL]. Zamiast drugiego argumentu można ustawić zmienną {ConnectionStringVariable}.");
            return 2;
        }

        try
        {
            var report = await Transfer.RunAsync(args[0], connectionString);
            Console.WriteLine($"{"Tabela",-24}{"SQLite",10}{"Azure SQL",12}");
            foreach (var row in report)
            {
                Console.WriteLine($"{row.Table,-24}{row.Source,10}{row.Target,12}{(row.Matches ? "" : "  NIEZGODNE")}");
            }

            if (report.All(x => x.Matches))
            {
                Console.WriteLine("Przeniesiono dane. Liczby rekordów są zgodne.");
                return 0;
            }

            Console.Error.WriteLine("Liczby rekordów się różnią. Transakcja wycofana, w bazie docelowej nic nie zmieniono (poza migracjami).");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Przerwano: {ex.Message}");
            if (ex.InnerException is { } inner)
            {
                Console.Error.WriteLine(inner.Message);
            }

            return 1;
        }
    }
}
