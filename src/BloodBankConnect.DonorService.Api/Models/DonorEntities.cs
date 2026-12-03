using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Contracts.Enums;

namespace BloodBankConnect.DonorService.Api.Models;

public class DonorEntity
{
    public int DonorId { get; set; }

    [Required, StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, Phone, StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    public DateTime DateOfBirth { get; set; }
    public DateTime? LastDonationDate { get; set; }

    [Required, StringLength(80)]
    public string City { get; set; } = string.Empty;

    public bool IsEligible { get; set; } = true;
    public int BloodGroupId { get; set; }

    [Required, StringLength(5)]
    public string BloodGroupCode { get; set; } = string.Empty;

    public int? UserAccountId { get; set; }
    public UserAccountEntity? UserAccount { get; set; }

    public ICollection<CampRegistrationEntity> CampRegistrations { get; set; } = new List<CampRegistrationEntity>();

    public int CalculateAge(DateTime? asOf = null)
    {
        var today = (asOf ?? DateTime.Today).Date;
        var age = today.Year - DateOfBirth.Date.Year;
        if (DateOfBirth.Date > today.AddYears(-age)) age--;
        return age;
    }

    public bool MeetsCooldownRule(DateTime? asOf = null)
    {
        if (!LastDonationDate.HasValue) return true;
        return ((asOf ?? DateTime.Today).Date - LastDonationDate.Value.Date).TotalDays >= 90;
    }
}

public class DonationCampEntity
{
    public int CampId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string City { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string Venue { get; set; } = string.Empty;

    public DateTime CampDate { get; set; }
    public int TargetUnits { get; set; } = 50;
    public CampStatus Status { get; set; } = CampStatus.Scheduled;

    public ICollection<CampRegistrationEntity> Registrations { get; set; } = new List<CampRegistrationEntity>();
}

public class CampRegistrationEntity
{
    public int CampRegistrationId { get; set; }
    public int DonorId { get; set; }
    public DonorEntity? Donor { get; set; }
    public int CampId { get; set; }
    public DonationCampEntity? DonationCamp { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    public AttendanceStatus AttendanceStatus { get; set; } = AttendanceStatus.Registered;
}

public class UserAccountEntity
{
    public int UserAccountId { get; set; }

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(256)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    public UserRole Role { get; set; }
    public int? LinkedHospitalId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DonorEntity? Donor { get; set; }
}
