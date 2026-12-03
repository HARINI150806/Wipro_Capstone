using BloodBankConnect.Contracts.Enums;
using BloodBankConnect.DonorService.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.DonorService.Api.Data;

public class DonorDbContext : DbContext
{
    public DonorDbContext(DbContextOptions<DonorDbContext> options) : base(options) { }

    public DbSet<DonorEntity> Donors => Set<DonorEntity>();
    public DbSet<DonationCampEntity> DonationCamps => Set<DonationCampEntity>();
    public DbSet<CampRegistrationEntity> CampRegistrations => Set<CampRegistrationEntity>();
    public DbSet<UserAccountEntity> UserAccounts => Set<UserAccountEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<DonorEntity>(e =>
        {
            e.ToTable("Donors");
            e.HasKey(d => d.DonorId);
            e.HasIndex(d => d.Email).IsUnique();
            e.HasIndex(d => new { d.City, d.BloodGroupId, d.IsEligible });

            e.HasOne(d => d.UserAccount)
             .WithOne(u => u.Donor)
             .HasForeignKey<DonorEntity>(d => d.UserAccountId)
             .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<DonationCampEntity>(e =>
        {
            e.ToTable("DonationCamps");
            e.HasKey(c => c.CampId);
            e.HasIndex(c => new { c.City, c.CampDate });
        });

        modelBuilder.Entity<CampRegistrationEntity>(e =>
        {
            e.ToTable("CampRegistrations");
            e.HasKey(cr => cr.CampRegistrationId);
            e.HasIndex(cr => new { cr.DonorId, cr.CampId }).IsUnique();

            e.HasOne(cr => cr.Donor)
             .WithMany(d => d.CampRegistrations)
             .HasForeignKey(cr => cr.DonorId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(cr => cr.DonationCamp)
             .WithMany(c => c.Registrations)
             .HasForeignKey(cr => cr.CampId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserAccountEntity>(e =>
        {
            e.ToTable("UserAccounts");
            e.HasKey(u => u.UserAccountId);
            e.HasIndex(u => u.Email).IsUnique();
        });
    }
}

public static class DonorDbSeeder
{
    private static readonly string[] BloodGroupCodes = { "", "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-" };

    public static string GetBloodGroupCode(int bloodGroupId) =>
        bloodGroupId >= 1 && bloodGroupId < BloodGroupCodes.Length ? BloodGroupCodes[bloodGroupId] : "Unknown";

    public static async Task SeedAsync(DonorDbContext db, IConfiguration configuration)
    {
        if (await db.UserAccounts.AnyAsync()) return;

        var hasher = new PasswordHasher<UserAccountEntity>();
        var adminPass = configuration["SeedUsers:AdminPassword"] ?? $"Adm!{Guid.NewGuid():N}";
        var hospitalPass = configuration["SeedUsers:HospitalPassword"] ?? $"Hsp!{Guid.NewGuid():N}";
        var donorPass = configuration["SeedUsers:DonorPassword"] ?? $"Dnr!{Guid.NewGuid():N}";

        var admin = new UserAccountEntity { Email = "admin@bloodbankconnect.local", FullName = "System BloodBank Admin", Role = UserRole.Admin };
        admin.PasswordHash = hasher.HashPassword(admin, adminPass);

        var hospital = new UserAccountEntity { Email = "citygeneral@bloodbankconnect.local", FullName = "City General Hospital Coordinator", Role = UserRole.Hospital, LinkedHospitalId = 1 };
        hospital.PasswordHash = hasher.HashPassword(hospital, hospitalPass);

        var donorUser = new UserAccountEntity { Email = "aarav.sharma@bloodbankconnect.local", FullName = "Aarav Sharma", Role = UserRole.Donor };
        donorUser.PasswordHash = hasher.HashPassword(donorUser, donorPass);

        db.UserAccounts.AddRange(admin, hospital, donorUser);
        await db.SaveChangesAsync();

        var d1 = new DonorEntity
        {
            FullName = "Aarav Sharma",
            Email = "aarav.sharma@bloodbankconnect.local",
            Phone = "9876543210",
            DateOfBirth = new DateTime(1996, 5, 14),
            LastDonationDate = DateTime.Today.AddDays(-120),
            City = "Chennai",
            IsEligible = true,
            BloodGroupId = 8,
            BloodGroupCode = "O-",
            UserAccountId = donorUser.UserAccountId
        };
        var d2 = new DonorEntity
        {
            FullName = "Priya Nair",
            Email = "priya.nair@example.com",
            Phone = "9876501234",
            DateOfBirth = new DateTime(1993, 11, 2),
            LastDonationDate = DateTime.Today.AddDays(-150),
            City = "Chennai",
            IsEligible = true,
            BloodGroupId = 1,
            BloodGroupCode = "A+"
        };
        db.Donors.AddRange(d1, d2);

        var camp = new DonationCampEntity
        {
            Title = "Chennai Mega Blood Drive",
            City = "Chennai",
            Venue = "Tidel Park Atrium",
            CampDate = DateTime.Today.AddDays(10),
            TargetUnits = 120,
            Status = CampStatus.Scheduled
        };
        db.DonationCamps.Add(camp);
        await db.SaveChangesAsync();
    }
}
