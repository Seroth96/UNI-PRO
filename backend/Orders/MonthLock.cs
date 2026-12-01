using Backend.Data;

namespace Backend.Orders;

public class MonthLock(TimeProvider clock, IConfiguration configuration)
{
    public const string Message = "Tabela starsza niż 2 miesiące jest zablokowana do edycji.";

    private readonly int monthsBack = configuration.GetValue("Orders:EditableMonthsBack", 2);

    public bool IsLocked(string month) =>
        string.CompareOrdinal(month, MonthBoundary.Shift(MonthBoundary.CurrentMonth(clock), -monthsBack)) < 0;

    public bool IsLocked(Order order) => IsLocked(EffectiveMonth(order));

    public string EffectiveMonth(Order order)
    {
        if (order.PaidAt is not { } paid)
        {
            return MonthBoundary.CurrentMonth(clock);
        }

        var paidMonth = MonthBoundary.MonthOf(paid);
        return string.CompareOrdinal(paidMonth, order.ProductionMonth) > 0 ? paidMonth : order.ProductionMonth;
    }
}
