using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Orders;

public static class OrderNumbering
{
    public static async Task<int> NextNumberAsync(AppDbContext db, string numberedMonth, CancellationToken ct) =>
        (await db.Orders.Active().Where(x => x.NumberedMonth == numberedMonth).MaxAsync(x => (int?)x.OrderNumber, ct) ?? 0) + 1;

    public static async Task EnsureRolloverAsync(AppDbContext db, string month, CancellationToken ct)
    {
        var monthStart = MonthBoundary.StartOfMonthUtc(month);
        var carried = await db.Orders
            .Active()
            .Where(x => string.Compare(x.ProductionMonth, month) < 0 && string.Compare(x.NumberedMonth, month) < 0 && (x.ShippedAt == null || x.ShippedAt >= monthStart))
            .ToListAsync(ct);
        if (carried.Count == 0)
        {
            return;
        }

        var existing = await db.Orders.Active().Where(x => x.NumberedMonth == month).ToListAsync(ct);
        var alreadyRolledOver = existing.Any(x => string.CompareOrdinal(x.ProductionMonth, month) < 0);
        var number = alreadyRolledOver ? existing.Max(x => x.OrderNumber) : 0;

        foreach (var order in carried.OrderBy(x => x.Deadline).ThenBy(x => x.OrderNumber).ThenBy(x => x.Id))
        {
            order.OrderNumber = ++number;
            order.NumberedMonth = month;
        }

        if (!alreadyRolledOver)
        {
            foreach (var order in existing.OrderBy(x => x.OrderNumber).ThenBy(x => x.Id))
            {
                order.OrderNumber = ++number;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public static async Task PrepareRestoreAsync(AppDbContext db, Order order, string current, CancellationToken ct)
    {
        var visibleInCurrent =
            string.CompareOrdinal(order.ProductionMonth, current) < 0 &&
            string.CompareOrdinal(order.NumberedMonth, current) < 0 &&
            (order.ShippedAt is null || order.ShippedAt >= MonthBoundary.StartOfMonthUtc(current));

        if (visibleInCurrent)
        {
            order.NumberedMonth = current;
            order.OrderNumber = await NextNumberAsync(db, current, ct);
        }
        else if (await db.Orders.Active().AnyAsync(x => x.Id != order.Id && x.NumberedMonth == order.NumberedMonth && x.OrderNumber == order.OrderNumber, ct))
        {
            order.OrderNumber = await NextNumberAsync(db, order.NumberedMonth, ct);
        }
    }
}
