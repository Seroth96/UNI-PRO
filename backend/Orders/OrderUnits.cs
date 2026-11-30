using Backend.Data;

namespace Backend.Orders;

public static class OrderUnits
{
    public const int MaxQuantity = 500;

    public static bool HasUnits(Order order) => order.Quantity > 1;

    public static ProductionTaskStatus Aggregate(IReadOnlyCollection<ProductionTaskStatus> statuses)
    {
        if (statuses.All(x => x == ProductionTaskStatus.Done))
        {
            return ProductionTaskStatus.Done;
        }

        if (statuses.All(x => x == ProductionTaskStatus.NotApplicable))
        {
            return ProductionTaskStatus.NotApplicable;
        }

        return statuses.All(x => x == ProductionTaskStatus.Todo) ? ProductionTaskStatus.Todo : ProductionTaskStatus.InProgress;
    }

    public static void SetMainStage(Order order, OrderStage stage, ProductionTaskStatus status)
    {
        ApplyStage(stage, status);
        foreach (var unit in ActiveStages(order).Where(x => x.ProductionStageId == stage.ProductionStageId))
        {
            unit.Status = status;
        }
    }

    public static void SetMainPart(Order order, OrderCuttingPart part, ProductionTaskStatus status)
    {
        part.Status = status;
        foreach (var unit in ActiveParts(order).Where(x => x.CuttingPartId == part.CuttingPartId))
        {
            unit.Status = status;
        }
    }

    public static bool TrySetUnitStage(Order order, int unitNumber, int stageId, ProductionTaskStatus status, out OrderStage? main)
    {
        main = order.Stages.FirstOrDefault(x => x.ProductionStageId == stageId);
        var unit = ActiveStages(order).FirstOrDefault(x => x.UnitNumber == unitNumber && x.ProductionStageId == stageId);
        if (main is null || unit is null)
        {
            return false;
        }

        unit.Status = status;
        RecomputeStage(order, main);
        return true;
    }

    public static bool TrySetUnitPart(Order order, int unitNumber, int cuttingPartId, ProductionTaskStatus status, out OrderCuttingPart? main)
    {
        main = order.CuttingParts.FirstOrDefault(x => x.CuttingPartId == cuttingPartId);
        var unit = ActiveParts(order).FirstOrDefault(x => x.UnitNumber == unitNumber && x.CuttingPartId == cuttingPartId);
        if (main is null || unit is null)
        {
            return false;
        }

        unit.Status = status;
        RecomputeMainPart(order, main);
        return true;
    }

    public static void RecomputeMain(Order order)
    {
        if (!HasUnits(order))
        {
            return;
        }

        foreach (var stage in order.Stages)
        {
            RecomputeStage(order, stage);
        }

        foreach (var part in order.CuttingParts)
        {
            RecomputeMainPart(order, part);
        }
    }

    public static void AlignUnits(Order order, int previousQuantity, IReadOnlySet<int> defaultPartIds)
    {
        var target = order.Quantity;
        foreach (var row in order.UnitStages.Where(x => x.RemovedAt == null && (target <= 1 || x.UnitNumber > target)))
        {
            row.RemovedAt = DateTime.UtcNow;
        }

        foreach (var row in order.UnitCuttingParts.Where(x => x.RemovedAt == null && (target <= 1 || x.UnitNumber > target)))
        {
            row.RemovedAt = DateTime.UtcNow;
        }

        if (target <= 1)
        {
            return;
        }

        var copyFromMain = previousQuantity <= 1;
        var stageRows = order.UnitStages.ToDictionary(x => (x.UnitNumber, x.ProductionStageId));
        var partRows = order.UnitCuttingParts.ToDictionary(x => (x.UnitNumber, x.CuttingPartId));

        for (var unitNumber = 1; unitNumber <= target; unitNumber++)
        {
            foreach (var stage in order.Stages)
            {
                var start = copyFromMain ? stage.Status : ProductionTaskStatus.Todo;
                if (!stageRows.TryGetValue((unitNumber, stage.ProductionStageId), out var row))
                {
                    order.UnitStages.Add(new OrderUnitStage { UnitNumber = unitNumber, ProductionStageId = stage.ProductionStageId, Status = start });
                }
                else if (row.RemovedAt is not null)
                {
                    row.RemovedAt = null;
                    row.Status = start;
                }
            }

            foreach (var part in order.CuttingParts)
            {
                var start = copyFromMain ? part.Status : DefaultStatus(defaultPartIds, part.CuttingPartId);
                if (!partRows.TryGetValue((unitNumber, part.CuttingPartId), out var row))
                {
                    order.UnitCuttingParts.Add(new OrderUnitCuttingPart { UnitNumber = unitNumber, CuttingPartId = part.CuttingPartId, Status = start });
                }
                else if (row.RemovedAt is not null)
                {
                    row.RemovedAt = null;
                    row.Status = start;
                }
            }
        }
    }

    public static void ResetUnitPartsForFanTypeChange(Order order, IReadOnlySet<int> defaultPartIds)
    {
        var removed = order.CuttingParts.Where(x => x.CuttingPart.IsRemoved()).Select(x => x.CuttingPartId).ToHashSet();
        foreach (var unit in ActiveParts(order).Where(x => !removed.Contains(x.CuttingPartId) && x.Status is ProductionTaskStatus.Todo or ProductionTaskStatus.NotApplicable))
        {
            unit.Status = DefaultStatus(defaultPartIds, unit.CuttingPartId);
        }
    }

    public static ProductionTaskStatus DefaultStatus(IReadOnlySet<int> defaultPartIds, int partId) =>
        defaultPartIds.Contains(partId) ? ProductionTaskStatus.Todo : ProductionTaskStatus.NotApplicable;

    public static int? DoneCount(Order order, OrderStage stage) =>
        HasUnits(order) ? ActiveStages(order).Count(x => x.ProductionStageId == stage.ProductionStageId && x.Status == ProductionTaskStatus.Done) : null;

    public static int? DoneCount(Order order, OrderCuttingPart part) =>
        HasUnits(order) ? ActiveParts(order).Count(x => x.CuttingPartId == part.CuttingPartId && x.Status == ProductionTaskStatus.Done) : null;

    public static void ApplyStage(OrderStage stage, ProductionTaskStatus status)
    {
        stage.CompletedAt = status == ProductionTaskStatus.Done ? stage.CompletedAt ?? DateTime.UtcNow : null;
        stage.Status = status;
    }

    private static void RecomputeStage(Order order, OrderStage stage)
    {
        var statuses = ActiveStages(order).Where(x => x.ProductionStageId == stage.ProductionStageId).Select(x => x.Status).ToList();
        if (statuses.Count > 0)
        {
            ApplyStage(stage, Aggregate(statuses));
        }
    }

    private static void RecomputeMainPart(Order order, OrderCuttingPart part)
    {
        var statuses = ActiveParts(order).Where(x => x.CuttingPartId == part.CuttingPartId).Select(x => x.Status).ToList();
        if (statuses.Count > 0)
        {
            part.Status = Aggregate(statuses);
        }
    }

    private static IEnumerable<OrderUnitStage> ActiveStages(Order order) => order.UnitStages.Where(x => x.RemovedAt == null);

    private static IEnumerable<OrderUnitCuttingPart> ActiveParts(Order order) => order.UnitCuttingParts.Where(x => x.RemovedAt == null);
}
