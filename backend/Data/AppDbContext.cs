using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<FanType> FanTypes => Set<FanType>();
    public DbSet<CuttingPart> CuttingParts => Set<CuttingPart>();
    public DbSet<FanTypePart> FanTypeParts => Set<FanTypePart>();
    public DbSet<ProductionStage> ProductionStages => Set<ProductionStage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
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
    }
}
