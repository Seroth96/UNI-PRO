using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Backend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected AppDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<FanType> FanTypes => Set<FanType>();
    public DbSet<CuttingPart> CuttingParts => Set<CuttingPart>();
    public DbSet<FanTypePart> FanTypeParts => Set<FanTypePart>();
    public DbSet<ProductionStage> ProductionStages => Set<ProductionStage>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderNumberHistory> OrderNumberHistory => Set<OrderNumberHistory>();
    public DbSet<OrderStage> OrderStages => Set<OrderStage>();
    public DbSet<OrderCuttingPart> OrderCuttingParts => Set<OrderCuttingPart>();
    public DbSet<OrderUnitStage> OrderUnitStages => Set<OrderUnitStage>();
    public DbSet<OrderUnitCuttingPart> OrderUnitCuttingParts => Set<OrderUnitCuttingPart>();
    public DbSet<OrderUnitShipping> OrderUnitShippings => Set<OrderUnitShipping>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AttendanceEntry> AttendanceEntries => Set<AttendanceEntry>();
    public DbSet<EmployeeRate> EmployeeRates => Set<EmployeeRate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var removedAtConverter = new ValueConverter<DateTime?, DateTime?>(
            value => value,
            value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : value);

        modelBuilder.Entity<FanType>(entity =>
        {
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(32);
            entity.Property(x => x.Name).HasMaxLength(128);
            entity.HasData(DictionarySeedData.FanTypes);
        });

        modelBuilder.Entity<CuttingPart>(entity =>
        {
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(32);
            entity.Property(x => x.Name).HasMaxLength(128);
            entity.Property(x => x.ColumnGroup).HasMaxLength(32);
            entity.HasData(DictionarySeedData.CuttingParts);
        });

        modelBuilder.Entity<FanTypePart>(entity =>
        {
            entity.HasKey(x => new { x.FanTypeId, x.CuttingPartId });
            entity.HasOne(x => x.FanType).WithMany(x => x.Parts).HasForeignKey(x => x.FanTypeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.CuttingPart).WithMany(x => x.FanTypes).HasForeignKey(x => x.CuttingPartId).OnDelete(DeleteBehavior.Cascade);
            entity.HasData(DictionarySeedData.FanTypeParts);
        });

        modelBuilder.Entity<ProductionStage>(entity =>
        {
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(32);
            entity.Property(x => x.Name).HasMaxLength(128);
            entity.HasData(DictionarySeedData.ProductionStages);
        });

        modelBuilder.Entity<Material>(entity =>
        {
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(32);
            entity.Property(x => x.Name).HasMaxLength(128);
            entity.HasData(DictionarySeedData.Materials);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.ModelOrService).HasMaxLength(200);
            entity.Property(x => x.Company).HasMaxLength(100);
            entity.Property(x => x.MotorNote).HasMaxLength(100);
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.ProductionMonth).HasMaxLength(7);
            entity.Property(x => x.NumberedMonth).HasMaxLength(7);
            entity.HasIndex(x => new { x.ProductionMonth, x.OrderNumber });
            entity.HasIndex(x => new { x.NumberedMonth, x.OrderNumber });
            entity.HasOne(x => x.FanType).WithMany().HasForeignKey(x => x.FanTypeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OrderStage>(entity =>
        {
            entity.HasIndex(x => new { x.OrderId, x.ProductionStageId }).IsUnique();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.CompletedAt).HasConversion(
                value => value,
                value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : value);
            entity.HasOne(x => x.Order).WithMany(x => x.Stages).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.ProductionStage).WithMany().HasForeignKey(x => x.ProductionStageId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OrderCuttingPart>(entity =>
        {
            entity.HasIndex(x => new { x.OrderId, x.CuttingPartId }).IsUnique();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasOne(x => x.Order).WithMany(x => x.CuttingParts).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.CuttingPart).WithMany().HasForeignKey(x => x.CuttingPartId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OrderNumberHistory>(entity =>
        {
            entity.HasIndex(x => new { x.OrderId, x.Month }).IsUnique();
            entity.Property(x => x.Month).HasMaxLength(7);
            entity.HasOne(x => x.Order).WithMany(x => x.NumberHistory).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderUnitStage>(entity =>
        {
            entity.HasIndex(x => new { x.OrderId, x.UnitNumber, x.ProductionStageId }).IsUnique();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasOne(x => x.Order).WithMany(x => x.UnitStages).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.ProductionStage).WithMany().HasForeignKey(x => x.ProductionStageId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OrderUnitCuttingPart>(entity =>
        {
            entity.HasIndex(x => new { x.OrderId, x.UnitNumber, x.CuttingPartId }).IsUnique();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasOne(x => x.Order).WithMany(x => x.UnitCuttingParts).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.CuttingPart).WithMany().HasForeignKey(x => x.CuttingPartId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OrderUnitShipping>(entity =>
        {
            entity.HasIndex(x => new { x.OrderId, x.UnitNumber }).IsUnique();
            entity.HasOne(x => x.Order).WithMany(x => x.UnitShippings).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(x => x.ReadyToShipAt).HasConversion(removedAtConverter);
            entity.Property(x => x.PaidAt).HasConversion(removedAtConverter);
            entity.Property(x => x.ShippedAt).HasConversion(removedAtConverter);
        });

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.Property(x => x.FirstName).HasMaxLength(64);
            entity.Property(x => x.LastName).HasMaxLength(64);
        });

        modelBuilder.Entity<AttendanceEntry>(entity =>
        {
            entity.HasIndex(x => new { x.EmployeeId, x.Date }).IsUnique().HasFilter("\"RemovedAt\" IS NULL");
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Hours).HasPrecision(4, 2);
            entity.Property(x => x.Notes).HasMaxLength(500);
            entity.HasOne(x => x.Employee).WithMany(x => x.Entries).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EmployeeRate>(entity =>
        {
            entity.HasIndex(x => new { x.EmployeeId, x.EffectiveFrom }).IsUnique().HasFilter("\"RemovedAt\" IS NULL");
            entity.Property(x => x.HourlyRate).HasPrecision(10, 2);
            entity.Property(x => x.HourlyBonusRate).HasPrecision(10, 2);
            entity.HasOne(x => x.Employee).WithMany(x => x.Rates).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(x => typeof(ISoftDeletable).IsAssignableFrom(x.ClrType)))
        {
            modelBuilder.Entity(entityType.ClrType).Property(nameof(ISoftDeletable.RemovedAt)).HasConversion(removedAtConverter);
        }

        modelBuilder.Entity<Order>(entity =>
        {
            entity.Property(x => x.ReadyToShipAt).HasConversion(removedAtConverter);
            entity.Property(x => x.PaidAt).HasConversion(removedAtConverter);
            entity.Property(x => x.ShippedAt).HasConversion(removedAtConverter);
        });
    }
}
