using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Views;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.Web.Data;

public class BloodBankDbContext : DbContext
{
    public BloodBankDbContext(DbContextOptions<BloodBankDbContext> options)
        : base(options)
    {
    }

    // 6 Core Entities
    public DbSet<BloodGroup> BloodGroups => Set<BloodGroup>();
    public DbSet<Donor> Donors => Set<Donor>();
    public DbSet<BloodUnit> BloodUnits => Set<BloodUnit>();
    public DbSet<Hospital> Hospitals => Set<Hospital>();
    public DbSet<BloodRequest> Requests => Set<BloodRequest>();
    public DbSet<DonationCamp> DonationCamps => Set<DonationCamp>();

    // Additional Supporting Entities
    public DbSet<CampRegistration> CampRegistrations => Set<CampRegistration>();
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

    // Keyless SQL View Projection
    public DbSet<BloodGroupStockSummary> StockSummaries => Set<BloodGroupStockSummary>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // BloodGroup
        modelBuilder.Entity<BloodGroup>(entity =>
        {
            entity.ToTable("BloodGroups");
            entity.HasKey(bg => bg.BloodGroupId);
            entity.HasIndex(bg => bg.GroupCode).IsUnique();
        });

        // Donor
        modelBuilder.Entity<Donor>(entity =>
        {
            entity.ToTable("Donors");
            entity.HasKey(d => d.DonorId);
            entity.HasIndex(d => d.Email).IsUnique();
            entity.HasIndex(d => new { d.City, d.BloodGroupId, d.IsEligible })
                  .HasDatabaseName("IX_Donors_Search_City_Group_Eligible");

            entity.HasOne(d => d.BloodGroup)
                  .WithMany(bg => bg.Donors)
                  .HasForeignKey(d => d.BloodGroupId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(d => d.UserAccount)
                  .WithOne(u => u.Donor)
                  .HasForeignKey<Donor>(d => d.UserAccountId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // BloodUnit (Trigger trg_BloodUnit_AfterInsert_UpdateDonor attached in migration)
        modelBuilder.Entity<BloodUnit>(entity =>
        {
            entity.ToTable("BloodUnits", tb => tb.HasTrigger("trg_BloodUnit_AfterInsert_UpdateDonor"));
            entity.HasKey(bu => bu.BloodUnitId);
            entity.HasIndex(bu => bu.UnitCode).IsUnique();
            entity.HasIndex(bu => new { bu.BloodGroupId, bu.Status, bu.ExpiryDate })
                  .HasDatabaseName("IX_BloodUnits_Search_Group_Status_Expiry");

            entity.HasOne(bu => bu.BloodGroup)
                  .WithMany(bg => bg.BloodUnits)
                  .HasForeignKey(bu => bu.BloodGroupId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(bu => bu.Donor)
                  .WithMany(d => d.DonatedUnits)
                  .HasForeignKey(bu => bu.DonorId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(bu => bu.DonationCamp)
                  .WithMany(c => c.CollectedUnits)
                  .HasForeignKey(bu => bu.DonationCampId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(bu => bu.AllocatedRequest)
                  .WithMany(r => r.AllocatedUnits)
                  .HasForeignKey(bu => bu.AllocatedRequestId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // Hospital
        modelBuilder.Entity<Hospital>(entity =>
        {
            entity.ToTable("Hospitals");
            entity.HasKey(h => h.HospitalId);
            entity.HasIndex(h => h.LicenseNumber).IsUnique();
            entity.HasIndex(h => h.City).HasDatabaseName("IX_Hospitals_City");

            entity.HasOne(h => h.UserAccount)
                  .WithOne(u => u.Hospital)
                  .HasForeignKey<Hospital>(h => h.UserAccountId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // Request (Core Entity: BloodRequest -> Requests table)
        modelBuilder.Entity<BloodRequest>(entity =>
        {
            entity.ToTable("Requests");
            entity.HasKey(r => r.RequestId);
            entity.HasIndex(r => new { r.Status, r.UrgencyLevel, r.BloodGroupId })
                  .HasDatabaseName("IX_Requests_Search_Status_Urgency_Group");

            entity.HasOne(r => r.Hospital)
                  .WithMany(h => h.Requests)
                  .HasForeignKey(r => r.HospitalId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.BloodGroup)
                  .WithMany(bg => bg.Requests)
                  .HasForeignKey(r => r.BloodGroupId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // DonationCamp
        modelBuilder.Entity<DonationCamp>(entity =>
        {
            entity.ToTable("DonationCamps");
            entity.HasKey(c => c.CampId);
            entity.HasIndex(c => new { c.City, c.CampDate })
                  .HasDatabaseName("IX_DonationCamps_Search_City_Date");
        });

        // CampRegistration (Many-to-Many join entity)
        modelBuilder.Entity<CampRegistration>(entity =>
        {
            entity.ToTable("CampRegistrations");
            entity.HasKey(cr => cr.CampRegistrationId);
            entity.HasIndex(cr => new { cr.DonorId, cr.CampId }).IsUnique();

            entity.HasOne(cr => cr.Donor)
                  .WithMany(d => d.CampRegistrations)
                  .HasForeignKey(cr => cr.DonorId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(cr => cr.DonationCamp)
                  .WithMany(c => c.Registrations)
                  .HasForeignKey(cr => cr.CampId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // UserAccount
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("UserAccounts");
            entity.HasKey(u => u.UserAccountId);
            entity.HasIndex(u => u.Email).IsUnique();
        });

        // Keyless SQL View
        modelBuilder.Entity<BloodGroupStockSummary>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("vw_BloodGroupStockSummary");
        });

        // Seed 8 standard Blood Groups
        modelBuilder.Entity<BloodGroup>().HasData(
            new BloodGroup { BloodGroupId = 1, GroupCode = "A+", Description = "A Positive" },
            new BloodGroup { BloodGroupId = 2, GroupCode = "A-", Description = "A Negative" },
            new BloodGroup { BloodGroupId = 3, GroupCode = "B+", Description = "B Positive" },
            new BloodGroup { BloodGroupId = 4, GroupCode = "B-", Description = "B Negative" },
            new BloodGroup { BloodGroupId = 5, GroupCode = "AB+", Description = "AB Positive" },
            new BloodGroup { BloodGroupId = 6, GroupCode = "AB-", Description = "AB Negative" },
            new BloodGroup { BloodGroupId = 7, GroupCode = "O+", Description = "O Positive" },
            new BloodGroup { BloodGroupId = 8, GroupCode = "O-", Description = "O Negative" }
        );
    }
}
