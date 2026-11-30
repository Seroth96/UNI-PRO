using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Dictionaries;

public static class DictionaryEditEndpoints
{
    private const int CodeMaxLength = 32;
    private const int NameMaxLength = 128;

    public static void MapDictionaryEditEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/fan-types", CreateFanType);
        group.MapPut("/fan-types/{id:int}", UpdateFanType);
        group.MapDelete("/fan-types/{id:int}", DeleteFanType);
        group.MapPut("/fan-types/{fanTypeId:int}/parts", ReplaceFanTypeParts);

        group.MapPost("/cutting-parts", CreateCuttingPart);
        group.MapPut("/cutting-parts/{id:int}", UpdateCuttingPart);
        group.MapDelete("/cutting-parts/{id:int}", DeleteCuttingPart);

        group.MapPost("/materials", CreateMaterial);
        group.MapPut("/materials/{id:int}", UpdateMaterial);
        group.MapDelete("/materials/{id:int}", DeleteMaterial);
    }

    private static async Task<IResult> CreateFanType(FanTypeRequest request, AppDbContext db, CancellationToken ct)
    {
        var errors = ValidateCodeAndName(request.Code, request.Name, request.DisplayOrder);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var code = request.Code!.Trim().ToUpperInvariant();
        if (TakenMessage(await db.FanTypes.Select(x => new CodeUse(x.Code, x.RemovedAt != null)).ToListAsync(ct), code, "Typ wentylatora") is { } taken)
        {
            return Conflict(taken);
        }

        var fanType = new FanType { Code = code, Name = request.Name!.Trim(), DisplayOrder = request.DisplayOrder };
        db.FanTypes.Add(fanType);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/dictionaries/fan-types/{fanType.Id}", ToDto(fanType));
    }

    private static async Task<IResult> UpdateFanType(int id, FanTypeRequest request, AppDbContext db, CancellationToken ct)
    {
        var fanType = await db.FanTypes.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (fanType is null)
        {
            return Results.NotFound();
        }

        var errors = ValidateCodeAndName(request.Code, request.Name, request.DisplayOrder);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var code = request.Code!.Trim().ToUpperInvariant();
        if (TakenMessage(await db.FanTypes.Where(x => x.Id != id).Select(x => new CodeUse(x.Code, x.RemovedAt != null)).ToListAsync(ct), code, "Typ wentylatora") is { } taken)
        {
            return Conflict(taken);
        }

        fanType.Code = code;
        fanType.Name = request.Name!.Trim();
        fanType.DisplayOrder = request.DisplayOrder;
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(fanType));
    }

    private static async Task<IResult> DeleteFanType(int id, AppDbContext db, CancellationToken ct)
    {
        var fanType = await db.FanTypes.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (fanType is null)
        {
            return Results.NotFound();
        }

        fanType.RemovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ReplaceFanTypeParts(int fanTypeId, FanTypePartsRequest request, AppDbContext db, CancellationToken ct)
    {
        var fanType = await db.FanTypes.Active().FirstOrDefaultAsync(x => x.Id == fanTypeId, ct);
        if (fanType is null)
        {
            return Results.NotFound();
        }

        if (request.CuttingPartIds is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["cuttingPartIds"] = ["Lista części jest wymagana."] });
        }

        var ids = request.CuttingPartIds.Distinct().ToList();
        var known = await db.CuttingParts.Active().Where(x => ids.Contains(x.Id)).Select(x => x.Id).ToListAsync(ct);
        var unknown = ids.Except(known).ToList();
        if (unknown.Count > 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["cuttingPartIds"] = [$"Nieznane części: {string.Join(", ", unknown)}."],
            });
        }

        var existing = await db.FanTypeParts.Include(x => x.CuttingPart).Where(x => x.FanTypeId == fanTypeId).ToListAsync(ct);
        foreach (var link in existing.Where(x => !x.CuttingPart.IsRemoved()))
        {
            link.IsDefault = ids.Contains(link.CuttingPartId);
        }

        var present = existing.Select(x => x.CuttingPartId).ToHashSet();
        db.FanTypeParts.AddRange(ids.Where(id => !present.Contains(id)).Select(id => new FanTypePart { FanTypeId = fanTypeId, CuttingPartId = id, IsDefault = true }));
        await db.SaveChangesAsync(ct);

        var links = await db.FanTypeParts
            .Where(x => x.FanTypeId == fanTypeId && x.IsDefault && x.CuttingPart.RemovedAt == null)
            .OrderBy(x => x.CuttingPart.DisplayOrder)
            .Select(x => new FanTypePartDto(x.FanTypeId, x.FanType.Code, x.CuttingPartId, x.CuttingPart.Code, x.IsDefault))
            .ToListAsync(ct);
        return Results.Ok(links);
    }

    private static async Task<IResult> CreateCuttingPart(CuttingPartRequest request, AppDbContext db, CancellationToken ct)
    {
        var errors = ValidateCodeAndName(request.Code, request.Name, request.DisplayOrder);
        ValidateColumnGroup(request.ColumnGroup, errors);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var code = request.Code!.Trim();
        if (TakenMessage(await db.CuttingParts.Select(x => new CodeUse(x.Code, x.RemovedAt != null)).ToListAsync(ct), code, "Część") is { } taken)
        {
            return Conflict(taken);
        }

        var part = new CuttingPart
        {
            Code = code,
            Name = request.Name!.Trim(),
            IsCnc = request.IsCnc,
            DisplayOrder = request.DisplayOrder,
            ColumnGroup = string.IsNullOrWhiteSpace(request.ColumnGroup) ? null : request.ColumnGroup.Trim(),
        };
        db.CuttingParts.Add(part);

        var orderIds = await db.Orders.Select(x => x.Id).ToListAsync(ct);
        db.OrderCuttingParts.AddRange(orderIds.Select(orderId => new OrderCuttingPart { OrderId = orderId, CuttingPart = part, Status = ProductionTaskStatus.NotApplicable }));

        var multiUnitOrders = await db.Orders.Where(x => x.Quantity > 1).Select(x => new { x.Id, x.Quantity }).ToListAsync(ct);
        db.OrderUnitCuttingParts.AddRange(multiUnitOrders.SelectMany(order => Enumerable.Range(1, order.Quantity).Select(unitNumber =>
            new OrderUnitCuttingPart { OrderId = order.Id, UnitNumber = unitNumber, CuttingPart = part, Status = ProductionTaskStatus.NotApplicable })));
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/dictionaries/cutting-parts/{part.Id}", ToDto(part));
    }

    private static async Task<IResult> UpdateCuttingPart(int id, CuttingPartRequest request, AppDbContext db, CancellationToken ct)
    {
        var part = await db.CuttingParts.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (part is null)
        {
            return Results.NotFound();
        }

        var errors = ValidateCodeAndName(request.Code, request.Name, request.DisplayOrder);
        ValidateColumnGroup(request.ColumnGroup, errors);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var code = request.Code!.Trim();
        if (TakenMessage(await db.CuttingParts.Where(x => x.Id != id).Select(x => new CodeUse(x.Code, x.RemovedAt != null)).ToListAsync(ct), code, "Część") is { } taken)
        {
            return Conflict(taken);
        }

        part.Code = code;
        part.Name = request.Name!.Trim();
        part.IsCnc = request.IsCnc;
        part.DisplayOrder = request.DisplayOrder;
        part.ColumnGroup = string.IsNullOrWhiteSpace(request.ColumnGroup) ? null : request.ColumnGroup.Trim();
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(part));
    }

    private static async Task<IResult> DeleteCuttingPart(int id, AppDbContext db, CancellationToken ct)
    {
        var part = await db.CuttingParts.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (part is null)
        {
            return Results.NotFound();
        }

        part.RemovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> CreateMaterial(MaterialRequest request, AppDbContext db, CancellationToken ct)
    {
        var errors = ValidateCodeAndName(request.Code, request.Name, request.DisplayOrder);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var code = request.Code!.Trim();
        if (TakenMessage(await db.Materials.Select(x => new CodeUse(x.Code, x.RemovedAt != null)).ToListAsync(ct), code, "Materiał") is { } taken)
        {
            return Conflict(taken);
        }

        var material = new Material { Code = code, Name = request.Name!.Trim(), DisplayOrder = request.DisplayOrder, IsDefault = request.IsDefault };
        if (request.IsDefault)
        {
            await ClearDefault(db, null, ct);
        }

        db.Materials.Add(material);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/dictionaries/materials/{material.Id}", ToDto(material));
    }

    private static async Task<IResult> UpdateMaterial(int id, MaterialRequest request, AppDbContext db, CancellationToken ct)
    {
        var material = await db.Materials.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (material is null)
        {
            return Results.NotFound();
        }

        var errors = ValidateCodeAndName(request.Code, request.Name, request.DisplayOrder);
        if (material.IsDefault && !request.IsDefault)
        {
            errors["isDefault"] = ["Musi istnieć jeden materiał domyślny. Ustaw domyślny na innym materiale."];
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var code = request.Code!.Trim();
        if (TakenMessage(await db.Materials.Where(x => x.Id != id).Select(x => new CodeUse(x.Code, x.RemovedAt != null)).ToListAsync(ct), code, "Materiał") is { } taken)
        {
            return Conflict(taken);
        }

        if (request.IsDefault)
        {
            await ClearDefault(db, id, ct);
        }

        material.Code = code;
        material.Name = request.Name!.Trim();
        material.DisplayOrder = request.DisplayOrder;
        material.IsDefault = request.IsDefault;
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(material));
    }

    private static async Task<IResult> DeleteMaterial(int id, AppDbContext db, CancellationToken ct)
    {
        var material = await db.Materials.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (material is null)
        {
            return Results.NotFound();
        }

        if (material.IsDefault)
        {
            return Conflict($"Materiału {material.Code} nie można usunąć, bo jest domyślny. Najpierw ustaw domyślny na innym materiale.");
        }

        material.RemovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task ClearDefault(AppDbContext db, int? exceptId, CancellationToken ct)
    {
        foreach (var other in await db.Materials.Where(x => x.IsDefault && x.Id != exceptId).ToListAsync(ct))
        {
            other.IsDefault = false;
        }
    }

    private static Dictionary<string, string[]> ValidateCodeAndName(string? code, string? name, int displayOrder)
    {
        Dictionary<string, string[]> errors = new();

        if (string.IsNullOrWhiteSpace(code))
        {
            errors["code"] = ["Kod jest wymagany."];
        }
        else if (code.Trim().Length > CodeMaxLength)
        {
            errors["code"] = [$"Kod może mieć najwyżej {CodeMaxLength} znaki."];
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["Nazwa jest wymagana."];
        }
        else if (name.Trim().Length > NameMaxLength)
        {
            errors["name"] = [$"Nazwa może mieć najwyżej {NameMaxLength} znaków."];
        }

        if (displayOrder < 0)
        {
            errors["displayOrder"] = ["Kolejność nie może być ujemna."];
        }

        return errors;
    }

    private static void ValidateColumnGroup(string? columnGroup, Dictionary<string, string[]> errors)
    {
        if (columnGroup is not null && columnGroup.Trim().Length > CodeMaxLength)
        {
            errors["columnGroup"] = [$"Grupa kolumn może mieć najwyżej {CodeMaxLength} znaki."];
        }
    }

    private sealed record CodeUse(string Code, bool Removed);

    private static string? TakenMessage(IEnumerable<CodeUse> uses, string code, string label)
    {
        var match = uses.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            return null;
        }

        return match.Removed
            ? $"Kod {code} jest zajęty przez usunięty element ({label.ToLowerInvariant()}). Użyj innego kodu."
            : $"{label} o kodzie {code} już istnieje.";
    }

    private static IResult Conflict(string message) =>
        Results.Problem(detail: message, statusCode: StatusCodes.Status409Conflict, title: "Konflikt");

    private static FanTypeDto ToDto(FanType x) => new(x.Id, x.Code, x.Name, x.DisplayOrder);

    private static CuttingPartDto ToDto(CuttingPart x) => new(x.Id, x.Code, x.Name, x.IsCnc, x.DisplayOrder, x.ColumnGroup);

    private static MaterialDto ToDto(Material x) => new(x.Id, x.Code, x.Name, x.DisplayOrder, x.IsDefault);
}
