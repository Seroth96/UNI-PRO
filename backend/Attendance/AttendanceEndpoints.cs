using System.Globalization;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;

namespace Backend.Attendance;

public static class AttendanceEndpoints
{
    private const int NameMaxLength = 64;
    private const int NotesMaxLength = 500;
    private const string DayOffMessage = "W weekend lub święto można wpisać tylko obecność albo L4.";
    private static readonly TimeOnly DefaultStart = new(7, 0);
    private static readonly TimeOnly DefaultEnd = new(15, 0);

    public static void MapAttendanceEndpoints(this IEndpointRouteBuilder app)
    {
        var employees = app.MapGroup("/api/employees");
        employees.MapGet("/", GetEmployees);
        employees.MapPost("/", CreateEmployee);
        employees.MapPut("/order", ReorderEmployees);
        employees.MapPut("/{id:int}", UpdateEmployee);
        employees.MapDelete("/{id:int}", DeleteEmployee);
        employees.MapEmployeeRateEndpoints();

        var attendance = app.MapGroup("/api/attendance");
        attendance.MapGet("/", GetMonth);
        attendance.MapPut("/{employeeId:int}/{date}", SaveEntry);
        attendance.MapDelete("/{employeeId:int}/{date}", ClearEntry);
    }

    private static async Task<IResult> GetEmployees(AppDbContext db, CancellationToken ct, bool includeInactive = true)
    {
        var employees = await db.Employees.AsNoTracking().Active()
            .Where(x => includeInactive || x.IsActive)
            .OrderBy(x => x.DisplayOrder).ThenBy(x => x.LastName).ThenBy(x => x.FirstName).ThenBy(x => x.Id)
            .ToListAsync(ct);
        return Results.Ok(employees.Select(ToDto));
    }

    private static async Task<IResult> CreateEmployee(EmployeeRequest request, AppDbContext db, CancellationToken ct)
    {
        var errors = ValidateEmployee(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var employee = new Employee
        {
            FirstName = request.FirstName!.Trim(),
            LastName = request.LastName!.Trim(),
            IsActive = request.IsActive,
            DisplayOrder = request.DisplayOrder,
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/employees/{employee.Id}", ToDto(employee));
    }

    private static async Task<IResult> UpdateEmployee(int id, EmployeeRequest request, AppDbContext db, CancellationToken ct)
    {
        var employee = await db.Employees.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (employee is null)
        {
            return Results.NotFound();
        }

        var errors = ValidateEmployee(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        employee.FirstName = request.FirstName!.Trim();
        employee.LastName = request.LastName!.Trim();
        employee.IsActive = request.IsActive;
        employee.DisplayOrder = request.DisplayOrder;
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(employee));
    }

    private static async Task<IResult> ReorderEmployees(EmployeeOrderRequest request, AppDbContext db, CancellationToken ct)
    {
        var ids = request.Ids ?? [];
        if (ids.Length == 0 || ids.Distinct().Count() != ids.Length)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["ids"] = ["Podaj niepowtarzające się identyfikatory pracowników."] });
        }

        var employees = await db.Employees.Active().Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        if (employees.Count != ids.Length)
        {
            return Results.NotFound();
        }

        foreach (var employee in employees)
        {
            employee.DisplayOrder = Array.IndexOf(ids, employee.Id);
        }

        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> DeleteEmployee(int id, AppDbContext db, CancellationToken ct)
    {
        var employee = await db.Employees.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (employee is null)
        {
            return Results.NotFound();
        }

        employee.RemovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> GetMonth(string? month, AppDbContext db, CancellationToken ct)
    {
        if (!TryParseMonth(month, out var first))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["month"] = ["Miesiąc musi mieć format RRRR-MM."] });
        }

        var last = first.AddMonths(1).AddDays(-1);
        var entries = (await db.AttendanceEntries.AsNoTracking().Active()
                .Where(x => x.Date >= first && x.Date <= last)
                .OrderBy(x => x.Date)
                .ToListAsync(ct))
            .Where(WorkCalendar.Counts)
            .ToList();

        var withEntries = entries.Select(x => x.EmployeeId).Distinct().ToList();
        var employees = await db.Employees.AsNoTracking().Active()
            .Where(x => x.IsActive || withEntries.Contains(x.Id))
            .OrderBy(x => x.DisplayOrder).ThenBy(x => x.LastName).ThenBy(x => x.FirstName).ThenBy(x => x.Id)
            .ToListAsync(ct);

        var ids = employees.Select(x => x.Id).ToList();
        var rates = (await db.EmployeeRates.AsNoTracking().Active()
                .Where(x => ids.Contains(x.EmployeeId) && x.EffectiveFrom <= last)
                .ToListAsync(ct))
            .ToLookup(x => x.EmployeeId);

        var rows = employees.Select(employee =>
        {
            var own = entries.Where(x => x.EmployeeId == employee.Id).ToList();
            return new EmployeeAttendanceDto(
                employee.Id,
                employee.FirstName,
                employee.LastName,
                employee.IsActive,
                [.. own.Select(ToDto)],
                Summarize(own),
                PayCalculator.Calculate(own, [.. rates[employee.Id]], last));
        });

        return Results.Ok(new MonthAttendanceDto(month!, [.. rows]));
    }

    private static async Task<IResult> SaveEntry(int employeeId, string date, AttendanceEntryRequest request, AppDbContext db, MonthLock monthLock, CancellationToken ct)
    {
        if (!TryParseDate(date, out var day))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["date"] = ["Data musi mieć format RRRR-MM-DD."] });
        }

        if (monthLock.IsLocked(date[..7]))
        {
            return LockedMonth();
        }

        if (!await db.Employees.Active().AnyAsync(x => x.Id == employeeId, ct))
        {
            return Results.NotFound();
        }

        var errors = ValidateEntry(request, day);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var entry = await db.AttendanceEntries.Active().FirstOrDefaultAsync(x => x.EmployeeId == employeeId && x.Date == day, ct);
        if (entry is null)
        {
            entry = new AttendanceEntry { EmployeeId = employeeId, Date = day };
            db.AttendanceEntries.Add(entry);
        }

        var present = request.Status == AttendanceStatus.Present;
        var (start, end) = present ? WorkTimes(request) : (null, null);
        entry.Status = request.Status!.Value;
        entry.StartTime = start;
        entry.EndTime = end;
        entry.Hours = start is { } from && end is { } to ? Math.Round((decimal)(to - from).TotalHours, 2) : null;
        entry.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(entry));
    }

    internal static IResult LockedMonth() =>
        Results.Problem(detail: MonthLock.Message, statusCode: StatusCodes.Status409Conflict, title: "Konflikt");

    private static async Task<IResult> ClearEntry(int employeeId, string date, AppDbContext db, MonthLock monthLock, CancellationToken ct)
    {
        if (!TryParseDate(date, out var day))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["date"] = ["Data musi mieć format RRRR-MM-DD."] });
        }

        if (monthLock.IsLocked(date[..7]))
        {
            return LockedMonth();
        }

        if (!await db.Employees.Active().AnyAsync(x => x.Id == employeeId, ct))
        {
            return Results.NotFound();
        }

        var entry = await db.AttendanceEntries.Active().FirstOrDefaultAsync(x => x.EmployeeId == employeeId && x.Date == day, ct);
        if (entry is not null)
        {
            entry.RemovedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        return Results.NoContent();
    }

    private static AttendanceSummaryDto Summarize(IReadOnlyCollection<AttendanceEntry> entries) => new(
        entries.Count(x => x.Status == AttendanceStatus.Present),
        entries.Where(x => x.Status == AttendanceStatus.Present).Sum(x => x.Hours ?? 0),
        entries.Count(x => x.Status == AttendanceStatus.Vacation),
        entries.Count(x => x.Status == AttendanceStatus.SickLeave),
        entries.Count(x => x.Status == AttendanceStatus.Absent));

    private static Dictionary<string, string[]> ValidateEmployee(EmployeeRequest request)
    {
        Dictionary<string, string[]> errors = new();

        if (string.IsNullOrWhiteSpace(request.FirstName))
        {
            errors["firstName"] = ["Imię jest wymagane."];
        }
        else if (request.FirstName.Trim().Length > NameMaxLength)
        {
            errors["firstName"] = [$"Imię może mieć najwyżej {NameMaxLength} znaki."];
        }

        if (string.IsNullOrWhiteSpace(request.LastName))
        {
            errors["lastName"] = ["Nazwisko jest wymagane."];
        }
        else if (request.LastName.Trim().Length > NameMaxLength)
        {
            errors["lastName"] = [$"Nazwisko może mieć najwyżej {NameMaxLength} znaki."];
        }

        if (request.DisplayOrder < 0)
        {
            errors["displayOrder"] = ["Kolejność nie może być ujemna."];
        }

        return errors;
    }

    private static Dictionary<string, string[]> ValidateEntry(AttendanceEntryRequest request, DateOnly day)
    {
        Dictionary<string, string[]> errors = new();

        if (request.Status is null || !Enum.IsDefined(request.Status.Value))
        {
            errors["status"] = ["Status jest wymagany."];
        }
        else if (request.Status is not (AttendanceStatus.Present or AttendanceStatus.SickLeave) && WorkCalendar.IsDayOff(day))
        {
            errors["status"] = [DayOffMessage];
        }

        if (request.Status == AttendanceStatus.Present)
        {
            ValidateWorkTimes(request, errors);
        }

        if (request.Notes is not null && request.Notes.Trim().Length > NotesMaxLength)
        {
            errors["notes"] = [$"Uwagi mogą mieć najwyżej {NotesMaxLength} znaków."];
        }

        return errors;
    }

    private static void ValidateWorkTimes(AttendanceEntryRequest request, Dictionary<string, string[]> errors)
    {
        if (!string.IsNullOrWhiteSpace(request.StartTime) && ParseTime(request.StartTime) is null)
        {
            errors["startTime"] = [TimeFormatMessage("rozpoczęcia")];
        }

        if (!string.IsNullOrWhiteSpace(request.EndTime) && ParseTime(request.EndTime) is null)
        {
            errors["endTime"] = [TimeFormatMessage("zakończenia")];
        }

        if (errors.Count == 0)
        {
            var (start, end) = WorkTimes(request);
            if (end <= start)
            {
                errors["endTime"] = ["Godzina zakończenia musi być późniejsza niż godzina rozpoczęcia."];
            }
        }
    }

    private static (TimeOnly? Start, TimeOnly? End) WorkTimes(AttendanceEntryRequest request) =>
        (ParseTime(request.StartTime) ?? DefaultStart, ParseTime(request.EndTime) ?? DefaultEnd);

    private static string TimeFormatMessage(string name) => $"Godzina {name} musi mieć format GG:MM.";

    private static TimeOnly? ParseTime(string? value) =>
        TimeOnly.TryParseExact(value?.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    private static bool TryParseMonth(string? month, out DateOnly first)
    {
        first = default;
        return month is { Length: 7 } &&
            DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out first);
    }

    private static bool TryParseDate(string date, out DateOnly day) =>
        DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    private static EmployeeDto ToDto(Employee x) => new(x.Id, x.FirstName, x.LastName, x.IsActive, x.DisplayOrder);

    private static AttendanceEntryDto ToDto(AttendanceEntry x) => new(x.Date, x.Status, x.Hours, x.Notes, x.StartTime?.ToString("HH:mm"), x.EndTime?.ToString("HH:mm"));
}
