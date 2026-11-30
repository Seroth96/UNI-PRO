using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Dictionaries;

public static class DictionaryEndpoints
{
    public static void MapDictionaryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/dictionaries");

        group.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
            new DictionariesDto(
                await GetFanTypes(db, ct),
                await GetCuttingParts(db, null, ct),
                await GetFanTypeParts(db, ct),
                await GetProductionStages(db, ct),
                await GetMaterials(db, ct)));

        group.MapGet("/fan-types", async (AppDbContext db, CancellationToken ct) => await GetFanTypes(db, ct));

        group.MapGet("/cutting-parts", async (AppDbContext db, string? fanTypeCode, CancellationToken ct) =>
            await GetCuttingParts(db, fanTypeCode?.Trim().ToUpperInvariant(), ct));

        group.MapGet("/production-stages", async (AppDbContext db, CancellationToken ct) => await GetProductionStages(db, ct));

        group.MapGet("/materials", async (AppDbContext db, CancellationToken ct) => await GetMaterials(db, ct));

        group.MapDictionaryEditEndpoints();
    }

    private static async Task<List<MaterialDto>> GetMaterials(AppDbContext db, CancellationToken ct) =>
        await db.Materials
            .Active()
            .OrderBy(x => x.DisplayOrder)
            .Select(x => new MaterialDto(x.Id, x.Code, x.Name, x.DisplayOrder, x.IsDefault))
            .ToListAsync(ct);

    private static async Task<List<FanTypeDto>> GetFanTypes(AppDbContext db, CancellationToken ct) =>
        await db.FanTypes
            .Active()
            .OrderBy(x => x.DisplayOrder)
            .Select(x => new FanTypeDto(x.Id, x.Code, x.Name, x.DisplayOrder))
            .ToListAsync(ct);

    private static async Task<List<CuttingPartDto>> GetCuttingParts(AppDbContext db, string? fanTypeCode, CancellationToken ct)
    {
        var query = db.CuttingParts.Active();
        if (fanTypeCode is not null)
        {
            query = query.Where(x => x.FanTypes.Any(link => link.IsDefault && link.FanType.Code == fanTypeCode && link.FanType.RemovedAt == null));
        }

        return await query
            .OrderBy(x => x.DisplayOrder)
            .Select(x => new CuttingPartDto(x.Id, x.Code, x.Name, x.IsCnc, x.DisplayOrder, x.ColumnGroup))
            .ToListAsync(ct);
    }

    private static async Task<List<FanTypePartDto>> GetFanTypeParts(AppDbContext db, CancellationToken ct) =>
        await db.FanTypeParts
            .Where(x => x.IsDefault && x.FanType.RemovedAt == null && x.CuttingPart.RemovedAt == null)
            .OrderBy(x => x.FanType.DisplayOrder)
            .ThenBy(x => x.CuttingPart.DisplayOrder)
            .Select(x => new FanTypePartDto(x.FanTypeId, x.FanType.Code, x.CuttingPartId, x.CuttingPart.Code, x.IsDefault))
            .ToListAsync(ct);

    private static async Task<List<ProductionStageDto>> GetProductionStages(AppDbContext db, CancellationToken ct) =>
        await db.ProductionStages
            .OrderBy(x => x.DisplayOrder)
            .Select(x => new ProductionStageDto(x.Id, x.Code, x.Name, x.DisplayOrder))
            .ToListAsync(ct);
}
