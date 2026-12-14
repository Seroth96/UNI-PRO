using System.Globalization;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;

namespace Backend.Attendance;

public static class EmployeeRateEndpoints
{
    private const decimal MaxRate = 99_999_999.99m;
    private const string DuplicateMessage = "Stawka od tego dnia już istnieje.";

    public static void MapEmployeeRateEndpoints(this RouteGroupBuilder employees)
    {
        employees.MapGet("/{id:int}/rates", GetRates);
        employees.MapPost("/{id:int}/rates", AddRate);
        employees.MapPut("/{id:int}/rates/{rateId:int}", UpdateRate);
        employees.MapDelete("/{id:int}/rates/{rateId:int}", DeleteRate);
    }

    private static async Task<IResult> GetRates(int id, AppDbContext db, CancellationToken ct)
    {
        if (!await db.Employees.Active().AnyAsync(x => x.Id == id, ct))
        {
            return Results.NotFound();
        }

        var rates = await db.EmployeeRates.AsNoTracking().Active()
            .Where(x => x.EmployeeId == id)
            .OrderByDescending(x => x.EffectiveFrom)
            .ToListAsync(ct);
        return Results.Ok(rates.Select(ToDto));
    }

    private static async Task<IResult> AddRate(int id, EmployeeRateRequest request, AppDbContext db, MonthLock monthLock, CancellationToken ct)
    {
        if (!await db.Employees.Active().AnyAsync(x => x.Id == id, ct))
        {
            return Results.NotFound();
        }

        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var from = request.EffectiveFrom!.Value;
        if (monthLock.IsLocked(Month(from)))
        {
            return AttendanceEndpoints.LockedMonth();
        }

        var sameDay = db.EmployeeRates.Active().Where(x => x.EmployeeId == id && x.EffectiveFrom == from);
        if (await sameDay.AnyAsync(ct))
        {
            return Duplicate();
        }

        var rate = new EmployeeRate
        {
            EmployeeId = id,
            EffectiveFrom = from,
            HourlyRate = request.HourlyRate!.Value,
            HourlyBonusRate = request.HourlyBonusRate ?? EmployeeRate.DefaultBonusRate,
        };
        db.EmployeeRates.Add(rate);
        return await SaveUnlessTaken(db, sameDay, ct)
            ? Results.Created($"/api/employees/{id}/rates/{rate.Id}", ToDto(rate))
            : Duplicate();
    }

    private static async Task<IResult> UpdateRate(int id, int rateId, EmployeeRateRequest request, AppDbContext db, MonthLock monthLock, CancellationToken ct)
    {
        var rate = await FindRate(db, id, rateId, ct);
        if (rate is null)
        {
            return Results.NotFound();
        }

        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var from = request.EffectiveFrom!.Value;
        if (monthLock.IsLocked(Month(rate.EffectiveFrom)) || monthLock.IsLocked(Month(from)))
        {
            return AttendanceEndpoints.LockedMonth();
        }

        var sameDay = db.EmployeeRates.Active().Where(x => x.EmployeeId == id && x.EffectiveFrom == from && x.Id != rateId);
        if (await sameDay.AnyAsync(ct))
        {
            return Duplicate();
        }

        rate.EffectiveFrom = from;
        rate.HourlyRate = request.HourlyRate!.Value;
        rate.HourlyBonusRate = request.HourlyBonusRate ?? rate.HourlyBonusRate;
        return await SaveUnlessTaken(db, sameDay, ct) ? Results.Ok(ToDto(rate)) : Duplicate();
    }

    private static async Task<IResult> DeleteRate(int id, int rateId, AppDbContext db, MonthLock monthLock, CancellationToken ct)
    {
        var rate = await FindRate(db, id, rateId, ct);
        if (rate is null)
        {
            return Results.NotFound();
        }

        if (monthLock.IsLocked(Month(rate.EffectiveFrom)))
        {
            return AttendanceEndpoints.LockedMonth();
        }

        rate.RemovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static Task<EmployeeRate?> FindRate(AppDbContext db, int employeeId, int rateId, CancellationToken ct) =>
        db.EmployeeRates.Active()
            .FirstOrDefaultAsync(x => x.Id == rateId && x.EmployeeId == employeeId && x.Employee.RemovedAt == null, ct);

    private static async Task<bool> SaveUnlessTaken(AppDbContext db, IQueryable<EmployeeRate> sameDay, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (await sameDay.AnyAsync(ct))
            {
                return false;
            }

            throw;
        }
    }

    private static Dictionary<string, string[]> Validate(EmployeeRateRequest request)
    {
        Dictionary<string, string[]> errors = new();

        if (request.EffectiveFrom is null)
        {
            errors["effectiveFrom"] = ["Data początkowa jest wymagana."];
        }

        if (request.HourlyRate is not { } rate)
        {
            errors["hourlyRate"] = ["Stawka godzinowa jest wymagana."];
        }
        else if (!IsMoney(rate))
        {
            errors["hourlyRate"] = ["Stawka musi być liczbą od 0, najwyżej z dwoma miejscami po przecinku."];
        }

        if (request.HourlyBonusRate is { } bonus && !IsMoney(bonus))
        {
            errors["hourlyBonusRate"] = ["Premia musi być liczbą od 0, najwyżej z dwoma miejscami po przecinku."];
        }

        return errors;
    }

    private static bool IsMoney(decimal value) => value is >= 0 and <= MaxRate && decimal.Round(value, 2) == value;

    private static string Month(DateOnly day) => day.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    private static IResult Duplicate() =>
        Results.Problem(detail: DuplicateMessage, statusCode: StatusCodes.Status409Conflict, title: "Konflikt");

    private static EmployeeRateDto ToDto(EmployeeRate x) => new(x.Id, x.EffectiveFrom, PayCalculator.Money(x.HourlyRate), PayCalculator.Money(x.HourlyBonusRate));
}
