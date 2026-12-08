using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Orders;

public static class OrderNumbering
{
    public static async Task<int> NextNumberAsync(AppDbContext db, string numberedMonth, CancellationToken ct) =>
        (await db.Orders.Active().Where(x => x.NumberedMonth == numberedMonth).MaxAsync(x => (int?)x.OrderNumber, ct) ?? 0) + 1;

    public static async Task EnsureRolloverAsync(AppDbContext db, string month, CancellationToken ct)
    {
        if (await Carried(db, month).AnyAsync(ct))
        {
            await NumberingLock.RunAsync(db, () => RolloverAsync(db, month, ct), ct);
        }
    }

    private static IQueryable<Order> Carried(AppDbContext db, string month)
    {
        var monthStart = MonthBoundary.StartOfMonthUtc(month);
        return db.Orders
            .Active()
            .Where(x => string.Compare(x.ProductionMonth, month) < 0 && string.Compare(x.NumberedMonth, month) < 0 && (x.PaidAt == null || x.PaidAt >= monthStart));
    }

    private static async Task<bool> RolloverAsync(AppDbContext db, string month, CancellationToken ct)
    {
        var carried = await Carried(db, month).ToListAsync(ct);
        if (carried.Count == 0)
        {
            return false;
        }

        var existing = await db.Orders.Active().Where(x => x.NumberedMonth == month).ToListAsync(ct);
        var alreadyRolledOver = existing.Any(x => string.CompareOrdinal(x.ProductionMonth, month) < 0);
        var number = alreadyRolledOver ? existing.Max(x => x.OrderNumber) : 0;

        foreach (var order in carried.OrderBy(x => x.Deadline).ThenBy(x => x.OrderNumber).ThenBy(x => x.Id))
        {
            await RememberNumberAsync(db, order, ct);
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
        return true;
    }

    public static async Task PrepareRestoreAsync(AppDbContext db, Order order, string current, CancellationToken ct)
    {
        var visibleInCurrent =
            string.CompareOrdinal(order.ProductionMonth, current) < 0 &&
            string.CompareOrdinal(order.NumberedMonth, current) < 0 &&
            (order.PaidAt is null || order.PaidAt >= MonthBoundary.StartOfMonthUtc(current));

        if (visibleInCurrent)
        {
            await RememberNumberAsync(db, order, ct);
            order.NumberedMonth = current;
            order.OrderNumber = await NextNumberAsync(db, current, ct);
        }
        else if (await db.Orders.Active().AnyAsync(x => x.Id != order.Id && x.NumberedMonth == order.NumberedMonth && x.OrderNumber == order.OrderNumber, ct))
        {
            order.OrderNumber = await NextNumberAsync(db, order.NumberedMonth, ct);
        }
    }

    public static async Task<Dictionary<int, int>> NumbersForMonthAsync(AppDbContext db, string month, IEnumerable<int> orderIds, CancellationToken ct)
    {
        var ids = orderIds.ToList();
        return await db.OrderNumberHistory
            .AsNoTracking()
            .Where(x => x.Month == month && ids.Contains(x.OrderId))
            .ToDictionaryAsync(x => x.OrderId, x => x.Number, ct);
    }

    private static async Task RememberNumberAsync(AppDbContext db, Order order, CancellationToken ct)
    {
        var known = order.NumberHistory.Any(x => x.Month == order.NumberedMonth) ||
            await db.OrderNumberHistory.AnyAsync(x => x.OrderId == order.Id && x.Month == order.NumberedMonth, ct);
        if (!known)
        {
            db.OrderNumberHistory.Add(new OrderNumberHistory { OrderId = order.Id, Month = order.NumberedMonth, Number = order.OrderNumber });
        }
    }
}
