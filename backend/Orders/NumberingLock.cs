using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Orders;

public static class NumberingLock
{
    private const string SqlServerLock = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = N'OrderNumbering', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 20000;
        IF @result < 0 THROW 50000, N'Nie udało się zablokować numeracji zamówień.', 1;
        """;

    public static async ValueTask<object?> Filter(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        return await RunAsync(db, async () => await next(context), context.HttpContext.RequestAborted);
    }

    public static async Task<T> RunAsync<T>(AppDbContext db, Func<Task<T>> action, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await action();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            if (db.Database.IsSqlServer())
            {
                await db.Database.ExecuteSqlRawAsync(SqlServerLock, ct);
            }

            var result = await action();
            await transaction.CommitAsync(ct);
            return result;
        });
    }
}
