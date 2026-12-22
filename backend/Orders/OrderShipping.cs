using Backend.Data;

namespace Backend.Orders;

public static class OrderShipping
{
    public const string LockedMessage = "Zamówienie jest już w trakcie wysyłki. Cofnij status wysyłki, aby je zmienić.";

    public const string UnitLockedMessage = "Sztuka jest już w trakcie wysyłki. Cofnij status wysyłki sztuki, aby ją zmienić.";
    public const string PartialLockedMessage = "Część sztuk jest w trakcie wysyłki. Zmieniaj statusy w podwierszach.";
    public const string MixedStatesMessage = "Sztuki mają różne stany wysyłki. Zmieniaj je w podwierszach.";
    public const string UnitInShippingMessage = "Sztuka jest w trakcie wysyłki, więc nie można zmniejszyć liczby sztuk ani zmienić typu wentylatora.";

    public static ShippingStatus StatusOf(IShippingState state) =>
        state.ShippedAt is not null ? ShippingStatus.Shipped
        : state.PaidAt is not null ? ShippingStatus.Paid
        : state.ReadyToShipAt is not null ? ShippingStatus.ReadyToShip
        : ShippingStatus.None;

    public static bool IsLocked(Order order) => StatusOf(order) != ShippingStatus.None;

    public static IEnumerable<OrderUnitShipping> ActiveRows(Order order) => order.UnitShippings.Where(x => x.RemovedAt == null);

    public static bool HasUnitRows(Order order) => OrderUnits.HasUnits(order) && ActiveRows(order).Any();

    public static ShippingStatus UnitStatus(Order order, int unitNumber)
    {
        if (!HasUnitRows(order))
        {
            return StatusOf(order);
        }

        var row = ActiveRows(order).FirstOrDefault(x => x.UnitNumber == unitNumber);
        return row is null ? ShippingStatus.None : StatusOf(row);
    }

    public static bool IsUnitLocked(Order order, int unitNumber) => UnitStatus(order, unitNumber) != ShippingStatus.None;

    public static bool AnyUnitInShipping(Order order) =>
        OrderUnits.HasUnits(order) && Enumerable.Range(1, order.Quantity).Any(x => IsUnitLocked(order, x));

    public static bool IsUnitDone(Order order, int unitNumber)
    {
        var gotId = order.Stages.FirstOrDefault(x => x.ProductionStage.Code == "GOT")?.ProductionStageId;
        return order.UnitStages.Any(x => x.RemovedAt == null && x.UnitNumber == unitNumber && x.ProductionStageId == gotId && x.Status == ProductionTaskStatus.Done);
    }

    public static bool IsFinalStageDone(Order order) =>
        order.Stages.Any(x => x.ProductionStage.Code == "GOT" && x.Status == ProductionTaskStatus.Done);

    public static void Materialize(Order order)
    {
        if (HasUnitRows(order))
        {
            return;
        }

        var existing = order.UnitShippings.ToDictionary(x => x.UnitNumber);
        for (var number = 1; number <= order.Quantity; number++)
        {
            if (!existing.TryGetValue(number, out var row))
            {
                row = new OrderUnitShipping { UnitNumber = number };
                order.UnitShippings.Add(row);
            }

            row.RemovedAt = null;
            row.ReadyToShipAt = order.ReadyToShipAt;
            row.PaidAt = order.PaidAt;
            row.ShippedAt = order.ShippedAt;
        }
    }

    public static string? TransitionUnit(Order order, int unitNumber, ShippingStatus target, DateTime now)
    {
        Materialize(order);
        var row = ActiveRows(order).Single(x => x.UnitNumber == unitNumber);
        var error = Transition(row, target, now, IsUnitDone(order, unitNumber));
        if (error is null)
        {
            Recompute(order);
        }

        return error;
    }

    public static string? TransitionAllUnits(Order order, ShippingStatus target, DateTime now)
    {
        var statuses = Enumerable.Range(1, order.Quantity).Select(x => UnitStatus(order, x)).Distinct().ToList();
        if (statuses.Count > 1)
        {
            return MixedStatesMessage;
        }

        Materialize(order);
        foreach (var row in ActiveRows(order).Where(x => x.UnitNumber <= order.Quantity))
        {
            if (Transition(row, target, now, IsUnitDone(order, row.UnitNumber)) is { } error)
            {
                return error;
            }
        }

        Recompute(order);
        return null;
    }

    public static void Recompute(Order order)
    {
        if (!HasUnitRows(order))
        {
            return;
        }

        var rows = Enumerable.Range(1, order.Quantity)
            .Select(number => ActiveRows(order).FirstOrDefault(x => x.UnitNumber == number))
            .ToList();
        order.ReadyToShipAt = Latest(rows, x => x.ReadyToShipAt);
        order.PaidAt = Latest(rows, x => x.PaidAt);
        order.ShippedAt = Latest(rows, x => x.ShippedAt);
    }

    public static void AlignUnits(Order order, int previousQuantity)
    {
        var target = order.Quantity;
        if (previousQuantity > 1 && target <= 1 && ActiveRows(order).FirstOrDefault(x => x.UnitNumber == 1) is { } first)
        {
            order.ReadyToShipAt = first.ReadyToShipAt;
            order.PaidAt = first.PaidAt;
            order.ShippedAt = first.ShippedAt;
        }

        var hadRows = ActiveRows(order).Any();
        foreach (var row in order.UnitShippings.Where(x => x.RemovedAt == null && (target <= 1 || x.UnitNumber > target)))
        {
            row.RemovedAt = DateTime.UtcNow;
        }

        if (target <= 1 || !hadRows)
        {
            return;
        }

        var existing = order.UnitShippings.ToDictionary(x => x.UnitNumber);
        for (var number = 1; number <= target; number++)
        {
            if (!existing.TryGetValue(number, out var row))
            {
                order.UnitShippings.Add(new OrderUnitShipping { UnitNumber = number });
            }
            else if (row.RemovedAt is not null)
            {
                row.RemovedAt = null;
                row.ReadyToShipAt = null;
                row.PaidAt = null;
                row.ShippedAt = null;
            }
        }

        Recompute(order);
    }

    private static DateTime? Latest(IReadOnlyList<OrderUnitShipping?> rows, Func<OrderUnitShipping, DateTime?> selector)
    {
        var dates = rows.Select(x => x is null ? null : selector(x)).ToList();
        return dates.All(x => x is not null) ? dates.Max() : null;
    }

    public static string? Transition(Order order, ShippingStatus target, DateTime now) =>
        Transition(order, target, now, IsFinalStageDone(order));

    private static string? Transition(IShippingState state, ShippingStatus target, DateTime now, bool finalStageDone)
    {
        var current = StatusOf(state);
        if (target == current + 1)
        {
            if (target == ShippingStatus.ReadyToShip && !finalStageDone)
            {
                return "Najpierw oznacz etap GOT jako gotowy.";
            }

            switch (target)
            {
                case ShippingStatus.ReadyToShip:
                    state.ReadyToShipAt = now;
                    break;
                case ShippingStatus.Paid:
                    state.PaidAt = now;
                    break;
                default:
                    state.ShippedAt = now;
                    break;
            }

            return null;
        }

        if (target == current - 1)
        {
            switch (current)
            {
                case ShippingStatus.ReadyToShip:
                    state.ReadyToShipAt = null;
                    break;
                case ShippingStatus.Paid:
                    state.PaidAt = null;
                    break;
                default:
                    state.ShippedAt = null;
                    break;
            }

            return null;
        }

        return "Status wysyłki zmienia się po kolei: Do wysyłki, Zapłacone, Wysłane (można cofnąć o jeden krok).";
    }

    public static string? DeleteBlockReason(Order order)
    {
        if (IsLocked(order) || AnyUnitInShipping(order))
        {
            return "Zamówienie jest w trakcie wysyłki, więc nie można go usunąć.";
        }

        var anyDone =
            order.Stages.Any(x => x.Status == ProductionTaskStatus.Done) ||
            order.CuttingParts.Any(x => x.Status == ProductionTaskStatus.Done) ||
            order.UnitStages.Any(x => x.RemovedAt == null && x.Status == ProductionTaskStatus.Done) ||
            order.UnitCuttingParts.Any(x => x.RemovedAt == null && x.Status == ProductionTaskStatus.Done);
        if (anyDone)
        {
            return "Zamówienie ma już wykonane etapy lub detale, więc nie można go usunąć.";
        }

        return string.CompareOrdinal(order.ProductionMonth, MonthBoundary.CurrentMonth()) < 0
            ? "Zamówienie zostało przeniesione z poprzedniego miesiąca, więc nie można go usunąć."
            : null;
    }
}
