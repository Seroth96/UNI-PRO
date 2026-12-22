using Backend.Attendance;
using Backend.Data;

namespace Backend.Tests;

public class PayCalculatorTests
{
    private static readonly DateOnly MonthEnd = new(2026, 12, 31);

    private static EmployeeRate Rate(string from, decimal hourly, decimal bonus = 2m, DateTime? removedAt = null) =>
        new() { EffectiveFrom = DateOnly.Parse(from), HourlyRate = hourly, HourlyBonusRate = bonus, RemovedAt = removedAt };

    private static AttendanceEntry Present(int day, decimal hours = 8m) =>
        new() { Date = new DateOnly(2026, 12, day), Status = AttendanceStatus.Present, Hours = hours };

    private static AttendanceEntry Away(int day, AttendanceStatus status) =>
        new() { Date = new DateOnly(2026, 12, day), Status = status };

    [Fact]
    public void Each_day_uses_the_rate_in_force_on_that_day()
    {
        var pay = PayCalculator.Calculate([Present(15), Present(16)], [Rate("2026-12-16", 40m, 5m), Rate("2026-12-01", 30m)], MonthEnd);

        Assert.Equal(560m, pay.BasePay);
        Assert.Equal(56m, pay.BonusPay);
        Assert.Equal(616m, pay.Total);
        Assert.Equal((40m, 5m), (pay.HourlyRate, pay.HourlyBonusRate));
    }

    [Fact]
    public void Rate_starting_on_the_first_day_covers_the_whole_month()
    {
        var pay = PayCalculator.Calculate([Present(1), Present(31)], [Rate("2026-11-10", 30m), Rate("2026-12-01", 40m)], MonthEnd);

        Assert.Equal(640m, pay.BasePay);
        Assert.Equal(16m, pay.WorkHours);
    }

    [Fact]
    public void Bonus_is_paid_only_for_presence()
    {
        var pay = PayCalculator.Calculate(
            [
                Present(1),
                Away(2, AttendanceStatus.Vacation),
                Away(3, AttendanceStatus.Absent),
                Away(4, AttendanceStatus.Excused),
                Away(7, AttendanceStatus.SickLeave),
            ],
            [Rate("2026-01-01", 25m)],
            MonthEnd);

        Assert.Equal(200m, pay.BasePay);
        Assert.Equal(16m, pay.BonusPay);
        Assert.Equal(200m, pay.VacationPay);
        Assert.Equal(112m, pay.SickLeavePay);
        Assert.Equal(528m, pay.Total);
    }

    [Fact]
    public void Vacation_pays_eight_hours_at_full_rate_without_bonus()
    {
        var pay = PayCalculator.Calculate(
            [Away(1, AttendanceStatus.Vacation), Away(2, AttendanceStatus.Vacation)], [Rate("2026-01-01", 30m, 2m)], MonthEnd);

        Assert.Equal((2, 16m), (pay.VacationDays, pay.VacationHours));
        Assert.Equal(480m, pay.VacationPay);
        Assert.Equal((0m, 0m, 0), (pay.BonusPay, pay.WorkHours, pay.PresentDays));
        Assert.Equal(480m, pay.Total);
    }

    [Fact]
    public void Vacation_uses_the_rate_in_force_on_each_day()
    {
        var pay = PayCalculator.Calculate(
            [Away(10, AttendanceStatus.Vacation), Away(20, AttendanceStatus.Vacation)],
            [Rate("2026-12-01", 30m), Rate("2026-12-15", 40m)],
            MonthEnd);

        Assert.Equal(560m, pay.VacationPay);
    }

    [Fact]
    public void Total_sums_components_each_rounded_once_with_halves_up()
    {
        var pay = PayCalculator.Calculate(
            [Present(1, 0.5m), Away(2, AttendanceStatus.Vacation), Away(3, AttendanceStatus.SickLeave)],
            [Rate("2026-01-01", 0.0625m, 0.01m)],
            MonthEnd);

        Assert.Equal(0.03m, pay.BasePay);
        Assert.Equal(0.01m, pay.BonusPay);
        Assert.Equal(0.50m, pay.VacationPay);
        Assert.Equal(0.28m, pay.SickLeavePay);
        Assert.Equal(0.82m, pay.Total);
        Assert.Equal((1, 1, 1), (pay.PresentDays, pay.VacationDays, pay.SickLeaveDays));
    }

    [Fact]
    public void Sick_leave_pays_one_thirtieth_of_168_hours_at_eighty_percent_without_bonus()
    {
        var pay = PayCalculator.Calculate(
            [Away(1, AttendanceStatus.SickLeave), Away(2, AttendanceStatus.SickLeave)], [Rate("2026-01-01", 25m, 5m)], MonthEnd);

        Assert.Equal(2, pay.SickLeaveDays);
        Assert.Equal(224m, pay.SickLeavePay);
        Assert.Equal(0m, pay.BonusPay);
        Assert.Equal(224m, pay.Total);
    }

    [Fact]
    public void Sick_leave_covers_every_calendar_day_of_december()
    {
        var pay = PayCalculator.Calculate(
            Enumerable.Range(1, 31).Select(day => Away(day, AttendanceStatus.SickLeave)).ToList(), [Rate("2026-01-01", 30m)], MonthEnd);

        Assert.Equal(31, pay.SickLeaveDays);
        Assert.Equal(4166.40m, pay.SickLeavePay);
        Assert.Equal(0m, pay.BonusPay);
        Assert.Equal(4166.40m, pay.Total);
    }

    [Fact]
    public void Sick_leave_uses_the_rate_in_force_on_each_day()
    {
        var pay = PayCalculator.Calculate(
            [Away(1, AttendanceStatus.SickLeave), Away(2, AttendanceStatus.SickLeave), Away(3, AttendanceStatus.SickLeave), Away(4, AttendanceStatus.SickLeave), Away(5, AttendanceStatus.SickLeave)],
            [Rate("2026-01-01", 30m), Rate("2026-12-03", 40m)],
            MonthEnd);

        Assert.Equal(806.40m, pay.SickLeavePay);
    }

    [Fact]
    public void Sick_leave_is_rounded_once_from_the_monthly_sum()
    {
        var pay = PayCalculator.Calculate(
            [Away(1, AttendanceStatus.SickLeave), Away(2, AttendanceStatus.SickLeave), Away(3, AttendanceStatus.SickLeave)], [Rate("2026-01-01", 30.01m)], MonthEnd);

        Assert.Equal(403.33m, pay.SickLeavePay);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 50)]
    public void Bonus_rate_is_configurable(int bonus, int expected)
    {
        var pay = PayCalculator.Calculate([Present(1, 10m)], [Rate("2026-01-01", 30m, bonus)], MonthEnd);

        Assert.Equal(expected, pay.BonusPay);
        Assert.Equal(300m + expected, pay.Total);
    }

    [Fact]
    public void Halves_of_a_grosz_are_rounded_away_from_zero_once_per_component()
    {
        var pay = PayCalculator.Calculate([Present(1, 0.5m)], [Rate("2026-01-01", 10.01m, 0.01m)], MonthEnd);

        Assert.Equal(5.01m, pay.BasePay);
        Assert.Equal(0.01m, pay.BonusPay);
        Assert.Equal(5.02m, pay.Total);
    }

    [Fact]
    public void Components_are_rounded_from_the_monthly_sum_not_per_day()
    {
        var pay = PayCalculator.Calculate([Present(1, 0.5m), Present(2, 0.5m)], [Rate("2026-01-01", 10.01m, 0m)], MonthEnd);

        Assert.Equal(10.01m, pay.BasePay);
    }

    [Fact]
    public void Days_without_a_rate_and_removed_rates_count_as_zero()
    {
        var before = PayCalculator.Calculate([Present(1)], [Rate("2026-12-02", 30m)], MonthEnd);
        var removed = PayCalculator.Calculate([Present(3)], [Rate("2026-12-02", 30m, 2m, DateTime.UtcNow)], MonthEnd);
        var none = PayCalculator.Calculate([Present(1), Away(2, AttendanceStatus.SickLeave)], [], MonthEnd);

        Assert.Equal(0m, before.Total);
        Assert.Equal(0m, removed.Total);
        Assert.Equal(new EmployeePayDto(0m, 0m, 8m, 1, 0, 0m, 1, 0m, 0m, 0m, 0m, 0m), none);
    }
}
