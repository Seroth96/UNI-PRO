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
        if (IsTaken(await db.FanTypes.Select(x => x.Code).ToListAsync(ct), code))
        {
            return Conflict($"Typ wentylatora o kodzie {code} już istnieje.");
        }

        var fanType = new FanType { Code = code, Name = request.Name!.Trim(), DisplayOrder = request.DisplayOrder };
        db.FanTypes.Add(fanType);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/dictionaries/fan-types/{fanType.Id}", ToDto(fanType));
    }

    private static async Task<IResult> UpdateFanType(int id, FanTypeRequest request, AppDbContext db, CancellationToken ct)
    {
        var fanType = await db.FanTypes.FirstOrDefaultAsync(x => x.Id == id, ct);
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
        if (IsTaken(await db.FanTypes.Where(x => x.Id != id).Select(x => x.Code).ToListAsync(ct), code))
        {
            return Conflict($"Typ wentylatora o kodzie {code} już istnieje.");
        }

        fanType.Code = code;
        fanType.Name = request.Name!.Trim();
        fanType.DisplayOrder = request.DisplayOrder;
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(fanType));
    }

    private static async Task<IResult> DeleteFanType(int id, AppDbContext db, CancellationToken ct)
    {
        var fanType = await db.FanTypes.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (fanType is null)
        {
            return Results.NotFound();
        }

        var orders = await db.Orders.CountAsync(x => x.FanTypeId == id, ct);
        if (orders > 0)
        {
            return Conflict($"Typu {fanType.Code} nie można usunąć, bo używa go {orders} zamówień. Najpierw zmień typ w tych zamówieniach albo je usuń.");
        }

        db.FanTypes.Remove(fanType);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ReplaceFanTypeParts(int fanTypeId, FanTypePartsRequest request, AppDbContext db, CancellationToken ct)
    {
        var fanType = await db.FanTypes.FirstOrDefaultAsync(x => x.Id == fanTypeId, ct);
        if (fanType is null)
        {
            return Results.NotFound();
        }

        if (request.CuttingPartIds is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["cuttingPartIds"] = ["Lista części jest wymagana."] });
        }

        var ids = request.CuttingPartIds.Distinct().ToList();
        var known = await db.CuttingParts.Where(x => ids.Contains(x.Id)).Select(x => x.Id).ToListAsync(ct);
        var unknown = ids.Except(known).ToList();
        if (unknown.Count > 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["cuttingPartIds"] = [$"Nieznane części: {string.Join(", ", unknown)}."],
            });
        }

        var existing = await db.FanTypeParts.Where(x => x.FanTypeId == fanTypeId).ToListAsync(ct);
        db.FanTypeParts.RemoveRange(existing.Where(x => !ids.Contains(x.CuttingPartId)));
        foreach (var link in existing.Where(x => ids.Contains(x.CuttingPartId)))
        {
            link.IsDefault = true;
        }

        var present = existing.Select(x => x.CuttingPartId).ToHashSet();
        db.FanTypeParts.AddRange(ids.Where(id => !present.Contains(id)).Select(id => new FanTypePart { FanTypeId = fanTypeId, CuttingPartId = id, IsDefault = true }));
        await db.SaveChangesAsync(ct);

        var links = await db.FanTypeParts
            .Where(x => x.FanTypeId == fanTypeId)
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
        if (IsTaken(await db.CuttingParts.Select(x => x.Code).ToListAsync(ct), code))
        {
            return Conflict($"Część o kodzie {code} już istnieje.");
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
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/dictionaries/cutting-parts/{part.Id}", ToDto(part));
    }

    private static async Task<IResult> UpdateCuttingPart(int id, CuttingPartRequest request, AppDbContext db, CancellationToken ct)
    {
        var part = await db.CuttingParts.FirstOrDefaultAsync(x => x.Id == id, ct);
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
        if (IsTaken(await db.CuttingParts.Where(x => x.Id != id).Select(x => x.Code).ToListAsync(ct), code))
        {
            return Conflict($"Część o kodzie {code} już istnieje.");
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
        var part = await db.CuttingParts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (part is null)
        {
            return Results.NotFound();
        }

        var inUse = await db.OrderCuttingParts.CountAsync(x => x.CuttingPartId == id && x.Status != ProductionTaskStatus.NotApplicable, ct);
        if (inUse > 0)
        {
            return Conflict($"Części {part.Code} nie można usunąć, bo ma status inny niż „Nie dotyczy” w {inUse} zamówieniach.");
        }

        db.OrderCuttingParts.RemoveRange(db.OrderCuttingParts.Where(x => x.CuttingPartId == id));
        db.CuttingParts.Remove(part);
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
        if (IsTaken(await db.Materials.Select(x => x.Code).ToListAsync(ct), code))
        {
            return Conflict($"Materiał o kodzie {code} już istnieje.");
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
        var material = await db.Materials.FirstOrDefaultAsync(x => x.Id == id, ct);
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
        if (IsTaken(await db.Materials.Where(x => x.Id != id).Select(x => x.Code).ToListAsync(ct), code))
        {
            return Conflict($"Materiał o kodzie {code} już istnieje.");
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
        var material = await db.Materials.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (material is null)
        {
            return Results.NotFound();
        }

        if (material.IsDefault)
        {
            return Conflict($"Materiału {material.Code} nie można usunąć, bo jest domyślny. Najpierw ustaw domyślny na innym materiale.");
        }

        var orders = await db.Orders.CountAsync(x => x.MaterialId == id, ct);
        if (orders > 0)
        {
            return Conflict($"Materiału {material.Code} nie można usunąć, bo używa go {orders} zamówień.");
        }

        db.Materials.Remove(material);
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

    private static bool IsTaken(IEnumerable<string> codes, string code) =>
        codes.Any(existing => string.Equals(existing, code, StringComparison.OrdinalIgnoreCase));

    private static IResult Conflict(string message) =>
        Results.Problem(detail: message, statusCode: StatusCodes.Status409Conflict, title: "Konflikt");

    private static FanTypeDto ToDto(FanType x) => new(x.Id, x.Code, x.Name, x.DisplayOrder);

    private static CuttingPartDto ToDto(CuttingPart x) => new(x.Id, x.Code, x.Name, x.IsCnc, x.DisplayOrder, x.ColumnGroup);

    private static MaterialDto ToDto(Material x) => new(x.Id, x.Code, x.Name, x.DisplayOrder, x.IsDefault);
}
