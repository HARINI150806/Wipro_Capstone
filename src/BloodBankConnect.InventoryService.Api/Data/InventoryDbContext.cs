using BloodBankConnect.Contracts.Enums;
using BloodBankConnect.InventoryService.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.InventoryService.Api.Data;

public class InventoryDbContext : DbContext
{
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options) { }

    public DbSet<BloodGroupEntity> BloodGroups => Set<BloodGroupEntity>();
    public DbSet<BloodUnitEntity> BloodUnits => Set<BloodUnitEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<BloodGroupEntity>(e =>
        {
            e.ToTable("BloodGroups");
            e.HasKey(bg => bg.BloodGroupId);
            e.HasIndex(bg => bg.GroupCode).IsUnique();
        });

        modelBuilder.Entity<BloodUnitEntity>(e =>
        {
            e.ToTable("BloodUnits");
            e.HasKey(bu => bu.BloodUnitId);
            e.HasIndex(bu => bu.UnitCode).IsUnique();
            e.HasIndex(bu => new { bu.BloodGroupId, bu.Status, bu.ExpiryDate });

            e.HasOne(bu => bu.BloodGroup)
             .WithMany(bg => bg.BloodUnits)
             .HasForeignKey(bu => bu.BloodGroupId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BloodGroupEntity>().HasData(
            new BloodGroupEntity { BloodGroupId = 1, GroupCode = "A+", Description = "A Positive" },
            new BloodGroupEntity { BloodGroupId = 2, GroupCode = "A-", Description = "A Negative" },
            new BloodGroupEntity { BloodGroupId = 3, GroupCode = "B+", Description = "B Positive" },
            new BloodGroupEntity { BloodGroupId = 4, GroupCode = "B-", Description = "B Negative" },
            new BloodGroupEntity { BloodGroupId = 5, GroupCode = "AB+", Description = "AB Positive" },
            new BloodGroupEntity { BloodGroupId = 6, GroupCode = "AB-", Description = "AB Negative" },
            new BloodGroupEntity { BloodGroupId = 7, GroupCode = "O+", Description = "O Positive" },
            new BloodGroupEntity { BloodGroupId = 8, GroupCode = "O-", Description = "O Negative" }
        );
    }
}

public static class InventoryDbSeeder
{
    public static async Task SeedAsync(InventoryDbContext db)
    {
        if (await db.BloodUnits.AnyAsync()) return;

        db.BloodUnits.AddRange(
            new BloodUnitEntity
            {
                UnitCode = "BU-2026-0001",
                BloodGroupId = 8,
                DonorId = 1,
                VolumeMl = 450,
                CollectionDate = DateTime.Today.AddDays(-25),
                ExpiryDate = DateTime.Today.AddDays(10),
                Status = BloodUnitStatus.Available
            },
            new BloodUnitEntity
            {
                UnitCode = "BU-2026-0002",
                BloodGroupId = 1,
                DonorId = 2,
                VolumeMl = 450,
                CollectionDate = DateTime.Today.AddDays(-10),
                ExpiryDate = DateTime.Today.AddDays(25),
                Status = BloodUnitStatus.Available
            },
            new BloodUnitEntity
            {
                UnitCode = "BU-2026-0003",
                BloodGroupId = 8,
                DonorId = 1,
                VolumeMl = 450,
                CollectionDate = DateTime.Today.AddDays(-31),
                ExpiryDate = DateTime.Today.AddDays(4),
                Status = BloodUnitStatus.Available
            }
        );

        await db.SaveChangesAsync();
    }
}
