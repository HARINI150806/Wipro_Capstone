using BloodBankConnect.Contracts.Enums;
using BloodBankConnect.RequestService.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.RequestService.Api.Data;

public class RequestDbContext : DbContext
{
    public RequestDbContext(DbContextOptions<RequestDbContext> options) : base(options) { }

    public DbSet<HospitalEntity> Hospitals => Set<HospitalEntity>();
    public DbSet<BloodRequestEntity> Requests => Set<BloodRequestEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<HospitalEntity>(e =>
        {
            e.ToTable("Hospitals");
            e.HasKey(h => h.HospitalId);
            e.HasIndex(h => h.LicenseNumber).IsUnique();
            e.HasIndex(h => h.City);
        });

        modelBuilder.Entity<BloodRequestEntity>(e =>
        {
            e.ToTable("Requests");
            e.HasKey(r => r.RequestId);
            e.HasIndex(r => new { r.Status, r.UrgencyLevel, r.BloodGroupId });

            e.HasOne(r => r.Hospital)
             .WithMany(h => h.Requests)
             .HasForeignKey(r => r.HospitalId)
             .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public static class RequestDbSeeder
{
    private static readonly string[] BloodGroupCodes = { "", "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-" };

    public static string GetBloodGroupCode(int bloodGroupId) =>
        bloodGroupId >= 1 && bloodGroupId < BloodGroupCodes.Length ? BloodGroupCodes[bloodGroupId] : "Unknown";

    public static async Task SeedAsync(RequestDbContext db)
    {
        if (await db.Hospitals.AnyAsync()) return;

        var h1 = new HospitalEntity
        {
            Name = "City General Hospital",
            LicenseNumber = "LIC-CHN-1001",
            City = "Chennai",
            Address = "14 Anna Salai, Chennai",
            ContactPhone = "9840011223"
        };
        var h2 = new HospitalEntity
        {
            Name = "Apollo Heart Centre",
            LicenseNumber = "LIC-BLR-2045",
            City = "Bengaluru",
            Address = "22 Bannerghatta Road, Bengaluru",
            ContactPhone = "9845099887"
        };
        db.Hospitals.AddRange(h1, h2);
        await db.SaveChangesAsync();

        db.Requests.Add(new BloodRequestEntity
        {
            HospitalId = h1.HospitalId,
            BloodGroupId = 8,
            BloodGroupCode = "O-",
            UnitsRequired = 2,
            UnitsFulfilled = 0,
            UrgencyLevel = RequestUrgency.Urgent,
            Status = RequestStatus.Pending,
            RequiredByDate = DateTime.Today.AddDays(1),
            Notes = "Emergency trauma surgery requirement"
        });
        await db.SaveChangesAsync();
    }
}
