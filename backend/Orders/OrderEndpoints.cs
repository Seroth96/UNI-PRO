using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Orders;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders");

        group.MapGet("/", GetOrders);
        group.MapGet("/{id:int}", GetOrder);
        group.MapPost("/", CreateOrder);
        group.MapPut("/{id:int}", UpdateOrder);
        group.MapDelete("/{id:int}", DeleteOrder);
        group.MapPatch("/{id:int}/stages/{stageId:int}", UpdateStageStatus);
        group.MapPatch("/{id:int}/cutting-parts/{cuttingPartId:int}", UpdateCuttingPartStatus);
    }

    private static async Task<IResult> GetOrders(
        AppDbContext db,
        string? month,
        string? company,
        string? fanTypeCode,
        string? search,
        CancellationToken ct,
        bool hideDone = false,
        bool includeArchived = false,
        bool includeCarryOver = false)
    {
        if (month is not null && !OrderValidator.IsValidMonth(month))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["month"] = [OrderValidator.InvalidMonthMessage] });
        }

        var query = OrdersWithDetails(db).AsNoTracking();

        if (month is not null && includeCarryOver)
        {
            var monthStart = MonthBoundary.StartOfMonthUtc(month);
            query = query.Where(x =>
                x.ProductionMonth == month ||
                (string.Compare(x.ProductionMonth, month) < 0 &&
                 !x.Stages.Any(s => s.ProductionStage.Code == "GOT" && s.Status == ProductionTaskStatus.Done &&
                                    (s.CompletedAt == null || s.CompletedAt < monthStart))));
        }
        else if (month is not null)
        {
            query = query.Where(x => x.ProductionMonth == month);
        }

        if (fanTypeCode is not null)
        {
            var code = fanTypeCode.Trim().ToUpperInvariant();
            query = query.Where(x => x.FanType.Code == code);
        }

        if (!includeArchived)
        {
            query = query.Where(x => !x.IsArchived);
        }

        if (hideDone)
        {
            query = query.Where(x => !x.Stages.Any(s => s.ProductionStage.Code == "GOT" && s.Status == ProductionTaskStatus.Done));
        }

        var orders = await query
            .OrderBy(x => x.ProductionMonth)
            .ThenBy(x => x.OrderNumber)
            .ThenBy(x => x.Id)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(company))
        {
            orders = orders.Where(x => Contains(x.Company, company)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            orders = orders
                .Where(x => Contains(x.ModelOrService, search) || Contains(x.Company, search) || Contains(x.MotorNote, search) || Contains(x.Notes, search))
                .ToList();
        }

        return Results.Ok(orders.Select(ToDto));
    }

    private static async Task<IResult> GetOrder(int id, AppDbContext db, CancellationToken ct)
    {
        var order = await OrdersWithDetails(db).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return order is null ? Results.NotFound() : Results.Ok(ToDto(order));
    }

    private static async Task<IResult> CreateOrder(OrderRequest request, AppDbContext db, CancellationToken ct)
    {
        var errors = await OrderValidator.ValidateAsync(db, request, ct);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var month = request.ProductionMonth!;
        var orderNumber = request.OrderNumber is > 0
            ? request.OrderNumber.Value
            : (await db.Orders.Where(x => x.ProductionMonth == month).MaxAsync(x => (int?)x.OrderNumber, ct) ?? 0) + 1;

        var materialId = request.MaterialId ?? await db.Materials.Active().Where(x => x.IsDefault).Select(x => x.Id).FirstAsync(ct);
        var defaultPartIds = await GetDefaultPartIds(db, request.FanTypeId, ct);
        var stageIds = await db.ProductionStages.Select(x => x.Id).ToListAsync(ct);
        var partIds = await db.CuttingParts.Select(x => x.Id).ToListAsync(ct);

        var order = new Order
        {
            OrderNumber = orderNumber,
            ModelOrService = request.ModelOrService!.Trim(),
            FanTypeId = request.FanTypeId,
            MaterialId = materialId,
            Company = request.Company!.Trim(),
            Quantity = request.Quantity,
            Deadline = request.Deadline!.Value,
            IsUrgent = request.IsUrgent,
            MotorNote = Normalize(request.MotorNote),
            Notes = Normalize(request.Notes),
            ProductionMonth = month,
            IsArchived = request.IsArchived,
            CreatedAt = DateTimeOffset.UtcNow,
            Stages = [.. stageIds.Select(stageId => new OrderStage { ProductionStageId = stageId, Status = ProductionTaskStatus.Todo })],
            CuttingParts = [.. partIds.Select(partId => new OrderCuttingPart { CuttingPartId = partId, Status = DefaultStatus(defaultPartIds, partId) })],
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        var created = await OrdersWithDetails(db).AsNoTracking().SingleAsync(x => x.Id == order.Id, ct);
        return Results.Created($"/api/orders/{order.Id}", ToDto(created));
    }

    private static async Task<IResult> UpdateOrder(int id, OrderRequest request, AppDbContext db, CancellationToken ct)
    {
        var order = await db.Orders.Active().Include(x => x.CuttingParts).ThenInclude(x => x.CuttingPart).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        var errors = await OrderValidator.ValidateAsync(db, request, ct, order);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (order.FanTypeId != request.FanTypeId)
        {
            var defaultPartIds = await GetDefaultPartIds(db, request.FanTypeId, ct);
            foreach (var part in order.CuttingParts.Where(x => !x.CuttingPart.IsRemoved() && x.Status is ProductionTaskStatus.Todo or ProductionTaskStatus.NotApplicable))
            {
                part.Status = DefaultStatus(defaultPartIds, part.CuttingPartId);
            }
        }

        if (request.OrderNumber is > 0)
        {
            order.OrderNumber = request.OrderNumber.Value;
        }

        order.ModelOrService = request.ModelOrService!.Trim();
        order.FanTypeId = request.FanTypeId;
        if (request.MaterialId is { } requestedMaterialId)
        {
            order.MaterialId = requestedMaterialId;
        }

        order.Company = request.Company!.Trim();
        order.Quantity = request.Quantity;
        order.Deadline = request.Deadline!.Value;
        order.IsUrgent = request.IsUrgent;
        order.MotorNote = Normalize(request.MotorNote);
        order.Notes = Normalize(request.Notes);
        order.ProductionMonth = request.ProductionMonth!;
        order.IsArchived = request.IsArchived;
        await db.SaveChangesAsync(ct);

        var updated = await OrdersWithDetails(db).AsNoTracking().SingleAsync(x => x.Id == id, ct);
        return Results.Ok(ToDto(updated));
    }

    private static async Task<IResult> DeleteOrder(int id, AppDbContext db, CancellationToken ct)
    {
        var order = await db.Orders.Active().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        order.RemovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> UpdateStageStatus(int id, int stageId, StatusRequest request, AppDbContext db, CancellationToken ct)
    {
        if (!IsValidStatus(request.Status))
        {
            return InvalidStatusResult();
        }

        var stage = await db.OrderStages
            .Include(x => x.ProductionStage)
            .FirstOrDefaultAsync(x => x.OrderId == id && x.ProductionStageId == stageId && x.Order.RemovedAt == null, ct);
        if (stage is null)
        {
            return Results.NotFound();
        }

        var status = request.Status!.Value;
        stage.CompletedAt = status == ProductionTaskStatus.Done ? stage.CompletedAt ?? DateTime.UtcNow : null;
        stage.Status = status;
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToStageDto(stage));
    }

    private static async Task<IResult> UpdateCuttingPartStatus(int id, int cuttingPartId, StatusRequest request, AppDbContext db, CancellationToken ct)
    {
        if (!IsValidStatus(request.Status))
        {
            return InvalidStatusResult();
        }

        var part = await db.OrderCuttingParts
            .Include(x => x.CuttingPart)
            .FirstOrDefaultAsync(x => x.OrderId == id && x.CuttingPartId == cuttingPartId && x.Order.RemovedAt == null, ct);
        if (part is null)
        {
            return Results.NotFound();
        }

        part.Status = request.Status!.Value;
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToPartDto(part));
    }

    private static IQueryable<Order> OrdersWithDetails(AppDbContext db) =>
        db.Orders
            .Active()
            .Include(x => x.FanType)
            .Include(x => x.Material)
            .Include(x => x.Stages).ThenInclude(x => x.ProductionStage)
            .Include(x => x.CuttingParts).ThenInclude(x => x.CuttingPart)
            .AsSplitQuery();

    private static async Task<HashSet<int>> GetDefaultPartIds(AppDbContext db, int fanTypeId, CancellationToken ct) =>
        (await db.FanTypeParts
            .Where(x => x.FanTypeId == fanTypeId && x.IsDefault && x.CuttingPart.RemovedAt == null)
            .Select(x => x.CuttingPartId)
            .ToListAsync(ct))
        .ToHashSet();

    private static ProductionTaskStatus DefaultStatus(HashSet<int> defaultPartIds, int partId) =>
        defaultPartIds.Contains(partId) ? ProductionTaskStatus.Todo : ProductionTaskStatus.NotApplicable;

    private static bool IsValidStatus(ProductionTaskStatus? status) => status is not null && Enum.IsDefined(status.Value);

    private static IResult InvalidStatusResult() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["status"] = ["Status musi mieć jedną z wartości: Todo, InProgress, Done, NotApplicable."],
        });

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool Contains(string? value, string text) =>
        value is not null && value.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase);

    private static OrderDto ToDto(Order order) => new(
        order.Id,
        order.OrderNumber,
        order.ModelOrService,
        order.FanTypeId,
        order.FanType.Code,
        order.FanType.IsRemoved(),
        order.MaterialId,
        order.Material.Code,
        order.Material.Name,
        order.Material.IsRemoved(),
        order.Company,
        order.Quantity,
        order.Deadline,
        order.IsUrgent,
        order.MotorNote,
        order.Notes,
        order.ProductionMonth,
        order.IsArchived,
        order.CreatedAt,
        [.. order.Stages.OrderBy(x => x.ProductionStage.DisplayOrder).Select(ToStageDto)],
        [.. order.CuttingParts
            .Where(x => !x.CuttingPart.IsRemoved() || x.Status != ProductionTaskStatus.NotApplicable)
            .OrderBy(x => x.CuttingPart.DisplayOrder)
            .Select(ToPartDto)]);

    private static OrderStageDto ToStageDto(OrderStage stage) =>
        new(stage.ProductionStageId, stage.ProductionStage.Code, stage.ProductionStage.Name, stage.ProductionStage.DisplayOrder, stage.Status, stage.CompletedAt);

    private static OrderCuttingPartDto ToPartDto(OrderCuttingPart part) =>
        new(part.CuttingPartId, part.CuttingPart.Code, part.CuttingPart.Name, part.CuttingPart.IsCnc, part.CuttingPart.DisplayOrder, part.CuttingPart.ColumnGroup, part.Status, part.CuttingPart.IsRemoved());
}
