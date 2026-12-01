namespace Backend.Orders;

public static class MonthBoundary
{
    private static readonly TimeZoneInfo Zone =
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Warsaw", out var zone) ? zone : TimeZoneInfo.Utc;

    public static string CurrentMonth() => CurrentMonth(TimeProvider.System);

    public static string CurrentMonth(TimeProvider clock) => TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, Zone).ToString("yyyy-MM");

    public static DateTime StartOfMonthUtc(string month)
    {
        var year = int.Parse(month[..4]);
        var monthNumber = int.Parse(month[5..]);
        return TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, monthNumber, 1, 0, 0, 0, DateTimeKind.Unspecified), Zone);
    }
}
