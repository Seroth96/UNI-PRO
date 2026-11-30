namespace Backend.Data;

public interface ISoftDeletable
{
    DateTime? RemovedAt { get; set; }
}

public static class SoftDeleteExtensions
{
    public static IQueryable<T> Active<T>(this IQueryable<T> query) where T : class, ISoftDeletable =>
        query.Where(x => x.RemovedAt == null);

    public static bool IsRemoved(this ISoftDeletable entity) => entity.RemovedAt is not null;
}
