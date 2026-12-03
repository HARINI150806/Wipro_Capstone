using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.Web.Data;

public static class DbInitializer
{
    public static string HashPassword(UserAccount user, string password)
    {
        var hasher = new PasswordHasher<UserAccount>();
        return hasher.HashPassword(user, password);
    }

    public static bool VerifyPassword(UserAccount user, string hashedPassword, string providedPassword)
    {
        var hasher = new PasswordHasher<UserAccount>();
        var result = hasher.VerifyHashedPassword(user, hashedPassword, providedPassword);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }

    public static async Task SeedAsync(BloodBankDbContext context, IConfiguration? configuration = null)
    {
        if (await context.UserAccounts.AnyAsync())
        {
            return;
        }

        var adminPass = configuration?["SeedUsers:AdminPassword"] ?? $"Adm!{Guid.NewGuid():N}";
        var hospitalPass = configuration?["SeedUsers:HospitalPassword"] ?? $"Hsp!{Guid.NewGuid():N}";
        var donorPass = configuration?["SeedUsers:DonorPassword"] ?? $"Dnr!{Guid.NewGuid():N}";

        var adminUser = new UserAccount
        {
            Email = "admin@bloodbankconnect.local",
            FullName = "System BloodBank Admin",
            Role = UserRole.Admin
        };
        adminUser.PasswordHash = HashPassword(adminUser, adminPass);

        var hospitalUser = new UserAccount
        {
            Email = "citygeneral@bloodbankconnect.local",
            FullName = "City General Hospital Coordinator",
            Role = UserRole.Hospital
        };
        hospitalUser.PasswordHash = HashPassword(hospitalUser, hospitalPass);

        var donorUser = new UserAccount
        {
            Email = "aarav.sharma@bloodbankconnect.local",
            FullName = "Aarav Sharma",
            Role = UserRole.Donor
        };
        donorUser.PasswordHash = HashPassword(donorUser, donorPass);

        context.UserAccounts.AddRange(adminUser, hospitalUser, donorUser);
        await context.SaveChangesAsync();

        var hospital1 = new Hospital
        {
            Name = "City General Hospital",
            LicenseNumber = "LIC-CHN-1001",
            City = "Chennai",
            Address = "14 Anna Salai, Chennai",
            ContactPhone = "9840011223",
            UserAccountId = hospitalUser.UserAccountId
        };
        var hospital2 = new Hospital
        {
            Name = "Apollo Heart Centre",
            LicenseNumber = "LIC-BLR-2045",
            City = "Bengaluru",
            Address = "22 Bannerghatta Road, Bengaluru",
            ContactPhone = "9845099887"
        };
        context.Hospitals.AddRange(hospital1, hospital2);
        await context.SaveChangesAsync();

        var donor1 = new Donor
        {
            FullName = "Aarav Sharma",
            Email = "aarav.sharma@bloodbankconnect.local",
            Phone = "9876543210",
            DateOfBirth = new DateTime(1996, 5, 14),
            LastDonationDate = DateTime.Today.AddDays(-120),
            City = "Chennai",
            IsEligible = true,
            BloodGroupId = 8, // O-
            UserAccountId = donorUser.UserAccountId
        };
        var donor2 = new Donor
        {
            FullName = "Priya Nair",
            Email = "priya.nair@example.com",
            Phone = "9876501234",
            DateOfBirth = new DateTime(1993, 11, 2),
            LastDonationDate = DateTime.Today.AddDays(-150),
            City = "Chennai",
            IsEligible = true,
            BloodGroupId = 1 // A+
        };
        var donor3 = new Donor
        {
            FullName = "Rohan Verma",
            Email = "rohan.verma@example.com",
            Phone = "9811122233",
            DateOfBirth = new DateTime(1998, 2, 19),
            LastDonationDate = DateTime.Today.AddDays(-30),
            City = "Bengaluru",
            IsEligible = false,
            BloodGroupId = 3 // B+
        };
        context.Donors.AddRange(donor1, donor2, donor3);
        await context.SaveChangesAsync();

        var camp1 = new DonationCamp
        {
            Title = "Chennai Mega Blood Drive",
            City = "Chennai",
            Venue = "Tidel Park Atrium",
            CampDate = DateTime.Today.AddDays(10),
            TargetUnits = 120,
            Status = CampStatus.Scheduled
        };
        var camp2 = new DonationCamp
        {
            Title = "Bengaluru Tech Park Camp",
            City = "Bengaluru",
            Venue = "Manyata Tech Park Hall B",
            CampDate = DateTime.Today.AddDays(18),
            TargetUnits = 80,
            Status = CampStatus.Scheduled
        };
        context.DonationCamps.AddRange(camp1, camp2);
        await context.SaveChangesAsync();

        context.CampRegistrations.Add(new CampRegistration
        {
            DonorId = donor1.DonorId,
            CampId = camp1.CampId,
            AttendanceStatus = AttendanceStatus.Registered
        });

        context.BloodUnits.AddRange(
            new BloodUnit
            {
                UnitCode = "BU-2026-0001",
                BloodGroupId = 8,
                DonorId = donor1.DonorId,
                VolumeMl = 450,
                CollectionDate = DateTime.Today.AddDays(-25),
                ExpiryDate = DateTime.Today.AddDays(10),
                Status = BloodUnitStatus.Available
            },
            new BloodUnit
            {
                UnitCode = "BU-2026-0002",
                BloodGroupId = 1,
                DonorId = donor2.DonorId,
                VolumeMl = 450,
                CollectionDate = DateTime.Today.AddDays(-10),
                ExpiryDate = DateTime.Today.AddDays(25),
                Status = BloodUnitStatus.Available
            },
            new BloodUnit
            {
                UnitCode = "BU-2026-0003",
                BloodGroupId = 3,
                DonorId = donor3.DonorId,
                VolumeMl = 350,
                CollectionDate = DateTime.Today.AddDays(-30),
                ExpiryDate = DateTime.Today.AddDays(5),
                Status = BloodUnitStatus.Available
            }
        );

        context.Requests.Add(new BloodRequest
        {
            HospitalId = hospital1.HospitalId,
            BloodGroupId = 8,
            UnitsRequired = 2,
            UnitsFulfilled = 0,
            UrgencyLevel = RequestUrgency.Urgent,
            Status = RequestStatus.Pending,
            RequiredByDate = DateTime.Today.AddDays(1),
            Notes = "Emergency trauma surgery requirement"
        });

        await context.SaveChangesAsync();
    }
}
