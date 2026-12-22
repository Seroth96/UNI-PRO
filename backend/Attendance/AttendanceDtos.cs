using Backend.Data;

namespace Backend.Attendance;

public record EmployeeRequest(string? FirstName, string? LastName, int DisplayOrder, bool IsActive = true);

public record AttendanceEntryRequest(AttendanceStatus? Status, string? Notes, string? StartTime = null, string? EndTime = null);

public record EmployeeOrderRequest(int[]? Ids);

public record EmployeeDto(int Id, string FirstName, string LastName, bool IsActive, int DisplayOrder);

public record AttendanceEntryDto(DateOnly Date, AttendanceStatus Status, decimal? Hours, string? Notes, string? StartTime, string? EndTime);

public record AttendanceSummaryDto(int PresentDays, decimal TotalHours, int VacationDays, int SickLeaveDays, int AbsentDays);

public record EmployeeAttendanceDto(
    int Id,
    string FirstName,
    string LastName,
    bool IsActive,
    IReadOnlyList<AttendanceEntryDto> Entries,
    AttendanceSummaryDto Summary,
    EmployeePayDto Pay);

public record EmployeeRateRequest(DateOnly? EffectiveFrom, decimal? HourlyRate, decimal? HourlyBonusRate = null);

public record EmployeeRateDto(int Id, DateOnly EffectiveFrom, decimal HourlyRate, decimal HourlyBonusRate);

public record EmployeePayDto(
    decimal HourlyRate,
    decimal HourlyBonusRate,
    decimal WorkHours,
    int PresentDays,
    int VacationDays,
    decimal VacationHours,
    int SickLeaveDays,
    decimal SickLeaveHours,
    decimal BasePay,
    decimal BonusPay,
    decimal VacationPay,
    decimal SickLeavePay,
    decimal Total);

public record MonthAttendanceDto(string Month, IReadOnlyList<EmployeeAttendanceDto> Employees);
