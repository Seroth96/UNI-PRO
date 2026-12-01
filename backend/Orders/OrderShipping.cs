using Backend.Data;

namespace Backend.Orders;

public static class OrderShipping
{
    public const string LockedMessage = "Zamówienie jest już w trakcie wysyłki. Cofnij status wysyłki, aby je zmienić.";

    public static ShippingStatus StatusOf(Order order) =>
        order.ShippedAt is not null ? ShippingStatus.Shipped
        : order.PaidAt is not null ? ShippingStatus.Paid
        : order.ReadyToShipAt is not null ? ShippingStatus.ReadyToShip
        : ShippingStatus.None;

    public static bool IsLocked(Order order) => StatusOf(order) != ShippingStatus.None;

    public static bool IsFinalStageDone(Order order) =>
        order.Stages.Any(x => x.ProductionStage.Code == "GOT" && x.Status == ProductionTaskStatus.Done);

    public static string? Transition(Order order, ShippingStatus target)
    {
        var current = StatusOf(order);
        if (target == current + 1)
        {
            if (target == ShippingStatus.ReadyToShip && !IsFinalStageDone(order))
            {
                return "Najpierw oznacz etap GOT jako gotowy.";
            }

            var now = DateTime.UtcNow;
            switch (target)
            {
                case ShippingStatus.ReadyToShip:
                    order.ReadyToShipAt = now;
                    break;
                case ShippingStatus.Paid:
                    order.PaidAt = now;
                    break;
                default:
                    order.ShippedAt = now;
                    break;
            }

            return null;
        }

        if (target == current - 1)
        {
            switch (current)
            {
                case ShippingStatus.ReadyToShip:
                    order.ReadyToShipAt = null;
                    break;
                case ShippingStatus.Paid:
                    order.PaidAt = null;
                    break;
                default:
                    order.ShippedAt = null;
                    break;
            }

            return null;
        }

        return "Status wysyłki zmienia się po kolei: Do wysyłki, Zapłacone, Wysłane (można cofnąć o jeden krok).";
    }

    public static string? DeleteBlockReason(Order order)
    {
        if (IsLocked(order))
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
