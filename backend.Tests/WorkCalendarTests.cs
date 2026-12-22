using Backend.Attendance;
using Backend.Data;

namespace Backend.Tests;

public class WorkCalendarTests
{
    [Fact]
    public void Counts_sick_leave_and_presence_on_days_off_but_not_other_absences()
    {
        var saturday = new DateOnly(2026, 12, 12);
        bool Counts(AttendanceStatus status, DateOnly date) => WorkCalendar.Counts(new() { Date = date, Status = status });

        Assert.True(Counts(AttendanceStatus.SickLeave, saturday));
        Assert.True(Counts(AttendanceStatus.SickLeave, new DateOnly(2026, 12, 25)));
        Assert.True(Counts(AttendanceStatus.Present, saturday));
        Assert.All([AttendanceStatus.Vacation, AttendanceStatus.Absent, AttendanceStatus.Excused], status => Assert.False(Counts(status, saturday)));
        Assert.True(Counts(AttendanceStatus.Vacation, new DateOnly(2026, 12, 14)));
    }

    [Theory]
    [InlineData(2026, "01-01 01-06 04-05 04-06 05-01 05-03 05-24 06-04 08-15 11-01 11-11 12-24 12-25 12-26")]
    [InlineData(2027, "01-01 01-06 03-28 03-29 05-01 05-03 05-16 05-27 08-15 11-01 11-11 12-24 12-25 12-26")]
    [InlineData(2038, "01-01 01-06 04-25 04-26 05-01 05-03 06-13 06-24 08-15 11-01 11-11 12-24 12-25 12-26")]
    public void Days_off_are_weekends_and_polish_public_holidays(int year, string holidays)
    {
        var expected = holidays.Split(' ').Select(x => DateOnly.Parse($"{year}-{x}")).ToHashSet();

        for (var day = new DateOnly(year, 1, 1); day.Year == year; day = day.AddDays(1))
        {
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            Assert.True(WorkCalendar.IsDayOff(day) == (weekend || expected.Contains(day)), day.ToString("O"));
        }
    }
}
