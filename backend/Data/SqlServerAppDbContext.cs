using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Backend.Data;

public class SqlServerAppDbContext(DbContextOptions<SqlServerAppDbContext> options) : AppDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Order>(entity =>
        {
            entity.Property(x => x.ModelOrService).HasMaxLength(OrderTextLimits.ModelOrService);
            entity.Property(x => x.Company).HasMaxLength(OrderTextLimits.Company);
            entity.Property(x => x.MotorNote).HasMaxLength(OrderTextLimits.MotorNote);
            entity.Property(x => x.Notes).HasMaxLength(OrderTextLimits.Notes);
        });
        modelBuilder.Entity<EmployeeRate>()
            .HasIndex(x => new { x.EmployeeId, x.EffectiveFrom })
            .HasFilter("[RemovedAt] IS NULL");
        modelBuilder.Entity<AttendanceEntry>()
            .HasIndex(x => new { x.EmployeeId, x.Date })
            .HasFilter("[RemovedAt] IS NULL");
    }
}

public class SqlServerDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SqlServerAppDbContext>
{
    public SqlServerAppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqlServerAppDbContext>().UseSqlServer("Server=design;Database=design").Options);
}
