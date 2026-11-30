using System.Text.RegularExpressions;
using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Orders;

public static partial class OrderValidator
{
    public const string InvalidMonthMessage = "Miesiąc produkcji musi mieć format RRRR-MM, np. 2026-11.";

    public static bool IsValidMonth(string? value) => value is not null && MonthPattern().IsMatch(value);

    public static async Task<Dictionary<string, string[]>> ValidateAsync(AppDbContext db, OrderRequest request, CancellationToken ct)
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

        if (request.Quantity < 1)
        {
            errors["quantity"] = ["Ilość musi być większa lub równa 1."];
        }

        if (request.Deadline is null)
        {
            errors["deadline"] = ["Termin jest wymagany."];
        }

        if (!IsValidMonth(request.ProductionMonth))
        {
            errors["productionMonth"] = [InvalidMonthMessage];
        }

        if (!await db.FanTypes.AnyAsync(x => x.Id == request.FanTypeId, ct))
        {
            errors["fanTypeId"] = ["Wybrany typ wentylatora nie istnieje."];
        }

        if (request.MaterialId is { } materialId && !await db.Materials.AnyAsync(x => x.Id == materialId, ct))
        {
            errors["materialId"] = ["Wybrany materiał nie istnieje."];
        }

        return errors;
    }

    [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$")]
    private static partial Regex MonthPattern();
}
