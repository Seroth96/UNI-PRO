namespace Backend.Orders;

public static class MonthBoundary
{
    private static readonly TimeZoneInfo Zone =
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Warsaw", out var zone) ? zone : TimeZoneInfo.Utc;

    public static string CurrentMonth() => CurrentMonth(TimeProvider.System);

    public static DateTime Now(TimeProvider clock) => TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, Zone);

    public static string Shift(string month, int delta) =>
        new DateTime(int.Parse(month[..4]), int.Parse(month[5..]), 1).AddMonths(delta).ToString("yyyy-MM");

    public static string MonthOf(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone).ToString("yyyy-MM");

    public static DateTime EndOfMonthUtc(string month) => StartOfMonthUtc(Shift(month, 1)).AddSeconds(-1);

    public static string CurrentMonth(TimeProvider clock) => TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, Zone).ToString("yyyy-MM");

    public static DateTime StartOfMonthUtc(string month)
    {
        var year = int.Parse(month[..4]);
        var monthNumber = int.Parse(month[5..]);
        return TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, monthNumber, 1, 0, 0, 0, DateTimeKind.Unspecified), Zone);
    }
}
