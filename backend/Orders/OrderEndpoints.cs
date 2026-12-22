using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Orders;

public static class OrderEndpoints
{
    public const string FutureMonthMessage = "Tabela przyszłego miesiąca nie jest dostępna, dopóki ten miesiąc się nie rozpocznie.";

    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders");

        group.MapGet("/", GetOrders);
        group.MapGet("/removed", GetRemovedOrders);
        group.MapGet("/{id:int}", GetOrder);
        group.MapPost("/{id:int}/restore", RestoreOrder).AddEndpointFilter(NumberingLock.Filter);
        group.MapPost("/", CreateOrder).AddEndpointFilter(NumberingLock.Filter);
        group.MapPut("/{id:int}", UpdateOrder).AddEndpointFilter(NumberingLock.Filter);
        group.MapDelete("/{id:int}", DeleteOrder);
        group.MapPatch("/{id:int}/shipping", UpdateShipping);
        group.MapPatch("/{id:int}/units/{unitNumber:int}/shipping", UpdateUnitShipping);
        group.MapPatch("/{id:int}/stages/{stageId:int}", UpdateStageStatus);
        group.MapPatch("/{id:int}/cutting-parts/{cuttingPartId:int}", UpdateCuttingPartStatus);
        group.MapPatch("/{id:int}/units/{unitNumber:int}/stages/{stageId:int}", UpdateUnitStageStatus);
        group.MapPatch("/{id:int}/units/{unitNumber:int}/cutting-parts/{cuttingPartId:int}", UpdateUnitCuttingPartStatus);
    }

    private static async Task<IResult> GetOrders(
        AppDbContext db,
        string? month,
        string? company,
        string? fanTypeCode,
        string? search,
        TimeProvider clock,
        CancellationToken ct,
        bool hideDone = false,
        bool includeCarryOver = false)
    {
        if (month is not null && !OrderValidator.IsValidMonth(month))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["month"] = [OrderValidator.InvalidMonthMessage] });
        }

        var currentMonth = MonthBoundary.CurrentMonth(clock);
        if (month is not null && string.CompareOrdinal(month, currentMonth) > 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["month"] = [FutureMonthMessage] });
        }

        if (month == currentMonth)
        {
            await OrderNumbering.EnsureRolloverAsync(db, month, ct);
        }

        var query = InMonth(OrdersWithDetails(db).AsNoTracking(), month, includeCarryOver);

        if (fanTypeCode is not null)
        {
            var code = fanTypeCode.Trim().ToUpperInvariant();
            query = query.Where(x => x.FanType.Code == code);
        }

        if (hideDone)
        {
            query = query.Where(x => !x.Stages.Any(s => s.ProductionStage.Code == "GOT" && s.Status == ProductionTaskStatus.Done));
        }

        var loaded = await query.ToListAsync(ct);
        var numbers = month is null
            ? new Dictionary<int, int>()
            : await OrderNumbering.NumbersForMonthAsync(db, month, loaded.Select(x => x.Id), ct);
        int NumberIn(Order order) => month is not null && order.NumberedMonth != month && numbers.TryGetValue(order.Id, out var number) ? number : order.OrderNumber;
        var orders = loaded
            .OrderBy(NumberIn)
            .ThenBy(x => x.ProductionMonth)
            .ThenBy(x => x.Id)
            .ToList();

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

        return Results.Ok(orders.Select(order => ToDto(order, NumberIn(order))));
    }

    private static IQueryable<Order> InMonth(IQueryable<Order> query, string? month, bool includeCarryOver)
    {
        if (month is null)
        {
            return query;
        }

        if (!includeCarryOver)
        {
            return query.Where(x => x.ProductionMonth == month);
        }

        var monthStart = MonthBoundary.StartOfMonthUtc(month);
        return query.Where(x =>
            x.ProductionMonth == month ||
            (string.Compare(x.ProductionMonth, month) < 0 && (x.PaidAt == null || x.PaidAt >= monthStart)));
    }

    private static async Task<IResult> GetRemovedOrders(AppDbContext db, CancellationToken ct)
    {
        var removed = await db.Orders
            .AsNoTracking()
            .Where(x => x.RemovedAt != null)
            .OrderByDescending(x => x.RemovedAt)
            .ThenByDescending(x => x.Id)
            .Select(x => new RemovedOrderDto(x.Id, x.OrderNumber, x.ModelOrService, x.FanType.Code, x.Company, x.Quantity, x.Deadline, x.ProductionMonth, x.RemovedAt!.Value))
            .ToListAsync(ct);
        return Results.Ok(removed);
    }

    private static async Task<IResult> RestoreOrder(int id, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        var order = await db.Orders.FirstOrDefaultAsync(x => x.Id == id && x.RemovedAt != null, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (monthLock.IsLocked(order.ProductionMonth))
        {
            return Conflict(MonthLock.Message);
        }

        var currentMonth = MonthBoundary.CurrentMonth(clock);
        await OrderNumbering.EnsureRolloverAsync(db, currentMonth, ct);
        await OrderNumbering.PrepareRestoreAsync(db, order, currentMonth, ct);
        order.RemovedAt = null;
        await db.SaveChangesAsync(ct);

        var restored = await OrdersWithDetails(db).AsNoTracking().SingleAsync(x => x.Id == id, ct);
        return Results.Ok(ToDto(restored));
    }

    private static async Task<IResult> GetOrder(int id, AppDbContext db, CancellationToken ct)
    {
        var order = await OrdersWithDetails(db).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return order is null ? Results.NotFound() : Results.Ok(ToDto(order));
    }

    private static async Task<IResult> CreateOrder(OrderRequest request, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        var errors = await OrderValidator.ValidateAsync(db, request, ct);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var month = request.ProductionMonth!;
        if (monthLock.IsLocked(month))
        {
            return Conflict(MonthLock.Message);
        }

        if (month == MonthBoundary.CurrentMonth(clock))
        {
            await OrderNumbering.EnsureRolloverAsync(db, month, ct);
        }

        var orderNumber = request.OrderNumber is > 0
            ? request.OrderNumber.Value
            : await OrderNumbering.NextNumberAsync(db, month, ct);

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
            NumberedMonth = month,
            CreatedAt = DateTimeOffset.UtcNow,
            Stages = [.. stageIds.Select(stageId => new OrderStage { ProductionStageId = stageId, Status = ProductionTaskStatus.Todo })],
            CuttingParts = [.. partIds.Select(partId => new OrderCuttingPart { CuttingPartId = partId, Status = DefaultStatus(defaultPartIds, partId) })],
        };

        OrderUnits.AlignUnits(order, 1, defaultPartIds);
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        var created = await OrdersWithDetails(db).AsNoTracking().SingleAsync(x => x.Id == order.Id, ct);
        return Results.Created($"/api/orders/{order.Id}", ToDto(created));
    }

    private static async Task<IResult> UpdateOrder(int id, OrderRequest request, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        var order = await LoadForUpdate(db, id, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (monthLock.IsLocked(order))
        {
            return Conflict(MonthLock.Message);
        }

        if (OrderShipping.IsLocked(order))
        {
            return Conflict(OrderShipping.LockedMessage);
        }

        var errors = await OrderValidator.ValidateAsync(db, request, ct, order);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (monthLock.IsLocked(request.ProductionMonth!))
        {
            return Conflict(MonthLock.Message);
        }

        if (HasUnitInShippingAbove(order, request.Quantity) || (order.FanTypeId != request.FanTypeId && OrderShipping.AnyUnitInShipping(order)))
        {
            return Conflict(OrderShipping.UnitInShippingMessage);
        }

        var defaultPartIds = await GetDefaultPartIds(db, request.FanTypeId, ct);
        var previousQuantity = order.Quantity;
        if (order.FanTypeId != request.FanTypeId)
        {
            foreach (var part in order.CuttingParts.Where(x => !x.CuttingPart.IsRemoved() && x.Status is ProductionTaskStatus.Todo or ProductionTaskStatus.NotApplicable))
            {
                part.Status = DefaultStatus(defaultPartIds, part.CuttingPartId);
            }

            OrderUnits.ResetUnitPartsForFanTypeChange(order, defaultPartIds);
        }

        if (order.ProductionMonth != request.ProductionMonth)
        {
            order.NumberedMonth = request.ProductionMonth!;
            order.OrderNumber = request.OrderNumber is > 0
                ? request.OrderNumber.Value
                : await OrderNumbering.NextNumberAsync(db, order.NumberedMonth, ct);
        }
        else if (request.OrderNumber is > 0)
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
        OrderUnits.AlignUnits(order, previousQuantity, defaultPartIds);
        OrderShipping.AlignUnits(order, previousQuantity);
        OrderUnits.RecomputeMain(order);
        await db.SaveChangesAsync(ct);

        var updated = await OrdersWithDetails(db).AsNoTracking().SingleAsync(x => x.Id == id, ct);
        return Results.Ok(ToDto(updated));
    }

    private static async Task<IResult> DeleteOrder(int id, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        var order = await LoadForUpdate(db, id, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (monthLock.IsLocked(order))
        {
            return Conflict(MonthLock.Message);
        }

        if (OrderShipping.DeleteBlockReason(order) is { } reason)
        {
            return Conflict(reason);
        }

        order.RemovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static IResult? ValidateShippingRequest(ShippingRequest request, string currentMonth, MonthLock monthLock)
    {
        if (request.Month is not null)
        {
            if (!OrderValidator.IsValidMonth(request.Month))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["month"] = [OrderValidator.InvalidMonthMessage] });
            }

            if (string.CompareOrdinal(request.Month, currentMonth) > 0)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["month"] = [FutureMonthMessage] });
            }

            if (monthLock.IsLocked(request.Month))
            {
                return Conflict(MonthLock.Message);
            }
        }

        if (request.Status is null || !Enum.IsDefined(request.Status.Value))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["status"] = ["Status wysyłki musi mieć jedną z wartości: None, ReadyToShip, Paid, Shipped."],
            });
        }

        return null;
    }

    private static DateTime ShippingStamp(ShippingRequest request, string currentMonth, TimeProvider clock) =>
        request.Month is not null && string.CompareOrdinal(request.Month, currentMonth) < 0
            ? MonthBoundary.EndOfMonthUtc(request.Month)
            : clock.GetUtcNow().UtcDateTime;

    private static async Task<IResult> UpdateShipping(int id, ShippingRequest request, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        var currentMonth = MonthBoundary.CurrentMonth(clock);
        if (ValidateShippingRequest(request, currentMonth, monthLock) is { } invalid)
        {
            return invalid;
        }

        var order = await LoadForUpdate(db, id, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (monthLock.IsLocked(order))
        {
            return Conflict(MonthLock.Message);
        }

        var stamp = ShippingStamp(request, currentMonth, clock);
        var error = OrderShipping.HasUnitRows(order)
            ? OrderShipping.TransitionAllUnits(order, request.Status!.Value, stamp)
            : OrderShipping.Transition(order, request.Status!.Value, stamp);
        if (error is not null)
        {
            return Conflict(error);
        }

        await db.SaveChangesAsync(ct);
        var updated = await OrdersWithDetails(db).AsNoTracking().SingleAsync(x => x.Id == id, ct);
        return Results.Ok(ToDto(updated));
    }

    private static async Task<IResult> UpdateUnitShipping(int id, int unitNumber, ShippingRequest request, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        var currentMonth = MonthBoundary.CurrentMonth(clock);
        if (ValidateShippingRequest(request, currentMonth, monthLock) is { } invalid)
        {
            return invalid;
        }

        var order = await LoadForUpdate(db, id, ct);
        if (order is null || !OrderUnits.HasUnits(order) || unitNumber < 1 || unitNumber > order.Quantity)
        {
            return Results.NotFound();
        }

        if (monthLock.IsLocked(order))
        {
            return Conflict(MonthLock.Message);
        }

        if (OrderShipping.TransitionUnit(order, unitNumber, request.Status!.Value, ShippingStamp(request, currentMonth, clock)) is { } error)
        {
            return Conflict(error);
        }

        await db.SaveChangesAsync(ct);
        var updated = await OrdersWithDetails(db).AsNoTracking().SingleAsync(x => x.Id == id, ct);
        return Results.Ok(ToDto(updated));
    }

    private static bool HasUnitInShippingAbove(Order order, int quantity) =>
        OrderUnits.HasUnits(order) &&
        Enumerable.Range(Math.Max(quantity, 1) + 1, Math.Max(order.Quantity - Math.Max(quantity, 1), 0)).Any(x => OrderShipping.IsUnitLocked(order, x));

    private static IResult? MainEditConflict(Order order) =>
        OrderShipping.IsLocked(order) ? Conflict(OrderShipping.LockedMessage)
        : OrderShipping.AnyUnitInShipping(order) ? Conflict(OrderShipping.PartialLockedMessage)
        : null;

    private static IResult Conflict(string message) =>
        Results.Problem(detail: message, statusCode: StatusCodes.Status409Conflict, title: "Konflikt");

    private static async Task<IResult> UpdateStageStatus(int id, int stageId, StatusRequest request, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        if (!IsValidStatus(request.Status))
        {
            return InvalidStatusResult();
        }

        var order = await LoadForUpdate(db, id, ct);
        var stage = order?.Stages.FirstOrDefault(x => x.ProductionStageId == stageId);
        if (order is null || stage is null)
        {
            return Results.NotFound();
        }

        if (monthLock.IsLocked(order))
        {
            return Conflict(MonthLock.Message);
        }

        if (MainEditConflict(order) is { } locked)
        {
            return locked;
        }

        OrderUnits.SetMainStage(order, stage, request.Status!.Value);
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToStageDto(order, stage));
    }

    private static async Task<IResult> UpdateUnitStageStatus(int id, int unitNumber, int stageId, StatusRequest request, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        if (!IsValidStatus(request.Status))
        {
            return InvalidStatusResult();
        }

        var order = await LoadForUpdate(db, id, ct);
        if (order is not null && monthLock.IsLocked(order))
        {
            return Conflict(MonthLock.Message);
        }

        if (order is not null && OrderShipping.IsUnitLocked(order, unitNumber))
        {
            return Conflict(OrderShipping.UnitLockedMessage);
        }

        if (order is null || !OrderUnits.TrySetUnitStage(order, unitNumber, stageId, request.Status!.Value, out var main) || main is null)
        {
            return Results.NotFound();
        }

        await db.SaveChangesAsync(ct);
        return Results.Ok(new UnitStageStatusDto(unitNumber, stageId, request.Status!.Value, ToStageDto(order, main)));
    }

    private static async Task<IResult> UpdateUnitCuttingPartStatus(int id, int unitNumber, int cuttingPartId, StatusRequest request, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        if (!IsValidStatus(request.Status))
        {
            return InvalidStatusResult();
        }

        var order = await LoadForUpdate(db, id, ct);
        if (order is not null && monthLock.IsLocked(order))
        {
            return Conflict(MonthLock.Message);
        }

        if (order is not null && OrderShipping.IsUnitLocked(order, unitNumber))
        {
            return Conflict(OrderShipping.UnitLockedMessage);
        }

        if (order is null || !OrderUnits.TrySetUnitPart(order, unitNumber, cuttingPartId, request.Status!.Value, out var main) || main is null)
        {
            return Results.NotFound();
        }

        await db.SaveChangesAsync(ct);
        return Results.Ok(new UnitCuttingPartStatusDto(unitNumber, cuttingPartId, request.Status!.Value, ToPartDto(order, main)));
    }

    private static async Task<IResult> UpdateCuttingPartStatus(int id, int cuttingPartId, StatusRequest request, AppDbContext db, TimeProvider clock, MonthLock monthLock, CancellationToken ct)
    {
        if (!IsValidStatus(request.Status))
        {
            return InvalidStatusResult();
        }

        var order = await LoadForUpdate(db, id, ct);
        var part = order?.CuttingParts.FirstOrDefault(x => x.CuttingPartId == cuttingPartId);
        if (order is null || part is null)
        {
            return Results.NotFound();
        }

        if (monthLock.IsLocked(order))
        {
            return Conflict(MonthLock.Message);
        }

        if (MainEditConflict(order) is { } locked)
        {
            return locked;
        }

        OrderUnits.SetMainPart(order, part, request.Status!.Value);
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToPartDto(order, part));
    }

    private static Task<Order?> LoadForUpdate(AppDbContext db, int id, CancellationToken ct) =>
        db.Orders
            .Active()
            .Include(x => x.Stages).ThenInclude(x => x.ProductionStage)
            .Include(x => x.CuttingParts).ThenInclude(x => x.CuttingPart)
            .Include(x => x.UnitStages)
            .Include(x => x.UnitCuttingParts)
            .Include(x => x.UnitShippings)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    private static IQueryable<Order> OrdersWithDetails(AppDbContext db) =>
        db.Orders
            .Active()
            .Include(x => x.FanType)
            .Include(x => x.Material)
            .Include(x => x.Stages).ThenInclude(x => x.ProductionStage)
            .Include(x => x.CuttingParts).ThenInclude(x => x.CuttingPart)
            .Include(x => x.UnitStages.Where(unit => unit.RemovedAt == null))
            .Include(x => x.UnitCuttingParts.Where(unit => unit.RemovedAt == null))
            .Include(x => x.UnitShippings.Where(unit => unit.RemovedAt == null))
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

    private static OrderDto ToDto(Order order, int? number = null) => new(
        order.Id,
        number ?? order.OrderNumber,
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
        order.CreatedAt,
        [.. order.Stages.OrderBy(x => x.ProductionStage.DisplayOrder).Select(x => ToStageDto(order, x))],
        [.. VisibleParts(order).Select(x => ToPartDto(order, x))],
        ToUnitDtos(order),
        OrderShipping.StatusOf(order),
        order.ReadyToShipAt,
        order.PaidAt,
        order.ShippedAt,
        OrderShipping.DeleteBlockReason(order) is null);

    private static IEnumerable<OrderCuttingPart> VisibleParts(Order order) =>
        order.CuttingParts
            .Where(x => !x.CuttingPart.IsRemoved() || x.Status != ProductionTaskStatus.NotApplicable)
            .OrderBy(x => x.CuttingPart.DisplayOrder);

    private static IReadOnlyList<OrderUnitDto> ToUnitDtos(Order order)
    {
        if (!OrderUnits.HasUnits(order))
        {
            return [];
        }

        var stageOrder = order.Stages.ToDictionary(x => x.ProductionStageId, x => x.ProductionStage.DisplayOrder);
        var partIds = VisibleParts(order).Select((x, index) => (x.CuttingPartId, index)).ToDictionary(x => x.CuttingPartId, x => x.index);
        var stages = order.UnitStages.ToLookup(x => x.UnitNumber);
        var parts = order.UnitCuttingParts.ToLookup(x => x.UnitNumber);

        return
        [
            .. Enumerable.Range(1, order.Quantity).Select(number => new OrderUnitDto(
                number,
                [.. stages[number].Where(x => stageOrder.ContainsKey(x.ProductionStageId)).OrderBy(x => stageOrder[x.ProductionStageId]).Select(x => new OrderUnitStageDto(x.ProductionStageId, x.Status))],
                [.. parts[number].Where(x => partIds.ContainsKey(x.CuttingPartId)).OrderBy(x => partIds[x.CuttingPartId]).Select(x => new OrderUnitCuttingPartDto(x.CuttingPartId, x.Status))],
                OrderShipping.UnitStatus(order, number))),
        ];
    }

    private static OrderStageDto ToStageDto(Order order, OrderStage stage) =>
        new(stage.ProductionStageId, stage.ProductionStage.Code, stage.ProductionStage.Name, stage.ProductionStage.DisplayOrder, stage.Status, stage.CompletedAt, OrderUnits.DoneCount(order, stage));

    private static OrderCuttingPartDto ToPartDto(Order order, OrderCuttingPart part) =>
        new(part.CuttingPartId, part.CuttingPart.Code, part.CuttingPart.Name, part.CuttingPart.IsCnc, part.CuttingPart.DisplayOrder, part.CuttingPart.ColumnGroup, part.Status, part.CuttingPart.IsRemoved(), OrderUnits.DoneCount(order, part));
}
