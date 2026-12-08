using System.Text.RegularExpressions;
using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Orders;

public static partial class OrderValidator
{
    public const string InvalidMonthMessage = "Miesiąc produkcji musi mieć format RRRR-MM, np. 2026-11.";

    public static bool IsValidMonth(string? value) => value is not null && MonthPattern().IsMatch(value);

    public static async Task<Dictionary<string, string[]>> ValidateAsync(AppDbContext db, OrderRequest request, CancellationToken ct, Order? current = null)
    {
        Dictionary<string, string[]> errors = new();

        if (string.IsNullOrWhiteSpace(request.ModelOrService))
        {
            errors["modelOrService"] = ["Model lub usługa jest wymagana."];
        }

        if (string.IsNullOrWhiteSpace(request.Company))
        {
            errors["company"] = ["Firma jest wymagana."];
        }

        CheckLength(errors, "modelOrService", "Model lub usługa", request.ModelOrService, OrderTextLimits.ModelOrService);
        CheckLength(errors, "company", "Firma", request.Company, OrderTextLimits.Company);
        CheckLength(errors, "motorNote", "Notatka do silnika", request.MotorNote, OrderTextLimits.MotorNote);
        CheckLength(errors, "notes", "Uwagi", request.Notes, OrderTextLimits.Notes);

        if (request.Quantity < 1)
        {
            errors["quantity"] = ["Ilość musi być większa lub równa 1."];
        }
        else if (request.Quantity > OrderUnits.MaxQuantity)
        {
            errors["quantity"] = [$"Ilość nie może być większa niż {OrderUnits.MaxQuantity}."];
        }

        if (request.Deadline is null)
        {
            errors["deadline"] = ["Termin jest wymagany."];
        }

        if (!IsValidMonth(request.ProductionMonth))
        {
            errors["productionMonth"] = [InvalidMonthMessage];
        }

        var keepsFanType = current is not null && current.FanTypeId == request.FanTypeId;
        if (!await db.FanTypes.AnyAsync(x => x.Id == request.FanTypeId && (keepsFanType || x.RemovedAt == null), ct))
        {
            errors["fanTypeId"] = ["Wybrany typ wentylatora nie istnieje lub został usunięty."];
        }

        if (request.MaterialId is { } materialId)
        {
            var keepsMaterial = current is not null && current.MaterialId == materialId;
            if (!await db.Materials.AnyAsync(x => x.Id == materialId && (keepsMaterial || x.RemovedAt == null), ct))
            {
                errors["materialId"] = ["Wybrany materiał nie istnieje lub został usunięty."];
            }
        }

        return errors;
    }

    private static void CheckLength(Dictionary<string, string[]> errors, string field, string label, string? value, int limit)
    {
        if (value?.Trim().Length > limit)
        {
            errors[field] = [$"{label}: maksymalnie {limit} znaków."];
        }
    }

    [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$")]
    private static partial Regex MonthPattern();
}
