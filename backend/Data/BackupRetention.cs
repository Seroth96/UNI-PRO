using System.Globalization;

namespace Backend.Data;

public static class BackupRetention
{
    public const string DailyPrefix = "unipro-daily-";

    public static string DailyName(DateOnly date, string extension) =>
        $"{DailyPrefix}{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}{extension}";

    public static string PreMigrationName(DateTime now, string migration, string extension) =>
        $"pre-migration-{now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{migration[(migration.IndexOf('_') + 1)..]}{extension}";

    public static IReadOnlyList<string> Expired(IEnumerable<string> names, string extension, DateOnly today, int retentionDays)
    {
        var oldestKept = today.AddDays(-retentionDays);
        return names
            .Select(name => (Name: name, Date: DailyDate(name, extension)))
            .Where(file => file.Date is not null)
            .GroupBy(file => (file.Date!.Value.Year, file.Date.Value.Month))
            .SelectMany(month => month.OrderBy(file => file.Date).Skip(1))
            .Where(file => file.Date < oldestKept)
            .Select(file => file.Name)
            .ToList();
    }

    private static DateOnly? DailyDate(string name, string extension) =>
        name.StartsWith(DailyPrefix, StringComparison.Ordinal)
        && name.EndsWith(extension, StringComparison.Ordinal)
        && name.Length > DailyPrefix.Length + extension.Length
        && DateOnly.TryParseExact(
            name[DailyPrefix.Length..^extension.Length],
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date)
            ? date
            : null;
}
