using Backend.Data;

namespace Backend.Attendance;

public static class WorkCalendar
{
    private static readonly (int Month, int Day)[] FixedHolidays =
        [(1, 1), (1, 6), (5, 1), (5, 3), (8, 15), (11, 1), (11, 11), (12, 24), (12, 25), (12, 26)];

    private static readonly int[] EasterOffsets = [0, 1, 49, 60];

    public static bool IsDayOff(DateOnly day)
    {
        if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || FixedHolidays.Contains((day.Month, day.Day)))
        {
            return true;
        }

        var easter = EasterSunday(day.Year);
        return EasterOffsets.Contains(day.DayNumber - easter.DayNumber);
    }

    public static bool Counts(AttendanceEntry entry) => entry.Status is AttendanceStatus.Present or AttendanceStatus.SickLeave || !IsDayOff(entry.Date);

    private static DateOnly EasterSunday(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var h = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30;
        var l = (32 + 2 * (b % 4) + 2 * (c / 4) - h - c % 4) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var n = h + l - 7 * m + 114;
        return new DateOnly(year, n / 31, n % 31 + 1);
    }
}
