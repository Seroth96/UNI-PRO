using Backend.Data;

namespace Backend.Attendance;

public static class PayCalculator
{
    public const decimal SickLeaveHoursPerDay = 8m;
    public const decimal SickLeaveFactor = 0.8m;

    public static EmployeePayDto Calculate(
        IReadOnlyCollection<AttendanceEntry> entries,
        IReadOnlyCollection<EmployeeRate> rates,
        DateOnly monthEnd)
    {
        var history = rates.Where(x => x.RemovedAt is null).OrderByDescending(x => x.EffectiveFrom).ToList();
        EmployeeRate? RateOn(DateOnly day) => history.FirstOrDefault(x => x.EffectiveFrom <= day);

        decimal workHours = 0, basePay = 0, bonusPay = 0, sickLeavePay = 0;
        var sickLeaveDays = 0;
        foreach (var entry in entries)
        {
            var rate = RateOn(entry.Date);
            if (entry.Status == AttendanceStatus.Present)
            {
                var hours = entry.Hours ?? 0;
                workHours += hours;
                basePay += hours * (rate?.HourlyRate ?? 0);
                bonusPay += hours * (rate?.HourlyBonusRate ?? 0);
            }
            else if (entry.Status == AttendanceStatus.SickLeave)
            {
                sickLeaveDays++;
                sickLeavePay += SickLeaveHoursPerDay * SickLeaveFactor * (rate?.HourlyRate ?? 0);
            }
        }

        basePay = Money(basePay);
        bonusPay = Money(bonusPay);
        sickLeavePay = Money(sickLeavePay);
        var current = RateOn(monthEnd);
        return new EmployeePayDto(
            Money(current?.HourlyRate ?? 0),
            Money(current?.HourlyBonusRate ?? 0),
            workHours,
            sickLeaveDays,
            basePay,
            bonusPay,
            sickLeavePay,
            basePay + bonusPay + sickLeavePay);
    }

    public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero) + 0.00m;
}
