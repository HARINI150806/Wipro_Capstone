using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Contracts.Enums;

namespace BloodBankConnect.Contracts.Dtos;

public class LoginRequestDto
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public class LoginResponseDto
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public int? DonorId { get; set; }
    public int? HospitalId { get; set; }
}

public class DonorDto
{
    public int DonorId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public DateTime? LastDonationDate { get; set; }
    public string City { get; set; } = string.Empty;
    public bool IsEligible { get; set; }
    public int BloodGroupId { get; set; }
    public string BloodGroupCode { get; set; } = string.Empty;
    public int Age { get; set; }
    public bool CurrentlyEligible { get; set; }
}

public class RegisterDonorDto : IValidatableObject
{
    public const int MinimumAge = 18;
    public const int MaximumAge = 65;
    public const int CooldownDays = 90;

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    [Required]
    public DateTime DateOfBirth { get; set; }

    public DateTime? LastDonationDate { get; set; }

    [Required]
    [StringLength(80, MinimumLength = 2)]
    public string City { get; set; } = string.Empty;

    public bool IsEligible { get; set; } = true;

    [Range(1, 8)]
    public int BloodGroupId { get; set; }

    [StringLength(100, MinimumLength = 6)]
    public string? Password { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var today = DateTime.Today;
        var age = today.Year - DateOfBirth.Date.Year;
        if (DateOfBirth.Date > today.AddYears(-age))
        {
            age--;
        }

        if (DateOfBirth.Date > today || age < MinimumAge || age > MaximumAge)
        {
            yield return new ValidationResult(
                $"Donor age must be between {MinimumAge} and {MaximumAge} years.",
                new[] { nameof(DateOfBirth) });
        }

        if (LastDonationDate.HasValue)
        {
            var last = LastDonationDate.Value.Date;
            if (last > today)
            {
                yield return new ValidationResult("Last donation date cannot be in the future.", new[] { nameof(LastDonationDate) });
            }
            else if (IsEligible && (today - last).TotalDays < CooldownDays)
            {
                yield return new ValidationResult(
                    $"Donor donated within the last {CooldownDays} days and is in cooldown.",
                    new[] { nameof(LastDonationDate), nameof(IsEligible) });
            }
        }
    }
}

public class BloodGroupDto
{
    public int BloodGroupId { get; set; }
    public string GroupCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class BloodGroupStockSummaryDto
{
    public int BloodGroupId { get; set; }
    public string GroupCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int TotalUnits { get; set; }
    public int AvailableUnits { get; set; }
    public int AllocatedUnits { get; set; }
    public int ExpiringSoonUnits { get; set; }
    public int ExpiredUnits { get; set; }
}

public class BloodUnitDto
{
    public int BloodUnitId { get; set; }
    public string UnitCode { get; set; } = string.Empty;
    public int BloodGroupId { get; set; }
    public string BloodGroupCode { get; set; } = string.Empty;
    public int DonorId { get; set; }
    public int? DonationCampId { get; set; }
    public int? AllocatedRequestId { get; set; }
    public int VolumeMl { get; set; }
    public DateTime CollectionDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public BloodUnitStatus Status { get; set; }
}

public class CreateBloodUnitDto : IValidatableObject
{
    [Required]
    [StringLength(30, MinimumLength = 3)]
    public string UnitCode { get; set; } = string.Empty;

    [Range(1, 8)]
    public int BloodGroupId { get; set; }

    [Range(1, int.MaxValue)]
    public int DonorId { get; set; }

    public int? DonationCampId { get; set; }

    [Range(250, 500)]
    public int VolumeMl { get; set; } = 450;

    [Required]
    public DateTime CollectionDate { get; set; } = DateTime.Today;

    [Required]
    public DateTime ExpiryDate { get; set; } = DateTime.Today.AddDays(35);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ExpiryDate.Date <= CollectionDate.Date)
        {
            yield return new ValidationResult(
                "ExpiryDate must be later than CollectionDate.",
                new[] { nameof(ExpiryDate) });
        }
    }
}

public class AllocateUnitsRequestDto
{
    [Range(1, int.MaxValue)]
    public int RequestId { get; set; }

    [Range(1, 8)]
    public int BloodGroupId { get; set; }

    [Range(1, 50)]
    public int UnitsNeeded { get; set; }
}

public class AllocateUnitsResponseDto
{
    public int AllocatedCount { get; set; }
    public IReadOnlyList<string> AllocatedUnitCodes { get; set; } = Array.Empty<string>();
}

public class ExpiryCheckResponseDto
{
    public int ExpiredUnitsFlagged { get; set; }
    public int NearingExpiryUnitsCount { get; set; }
    public IReadOnlyList<string> NearingExpiryUnitCodes { get; set; } = Array.Empty<string>();
}

public class HospitalDto
{
    public int HospitalId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string LicenseNumber { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
}

public class RegisterHospitalDto
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 3)]
    public string LicenseNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(80, MinimumLength = 2)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(250, MinimumLength = 5)]
    public string Address { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(20)]
    public string ContactPhone { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 6)]
    public string Password { get; set; } = string.Empty;
}

public class RegisterHospitalAccountDto
{
    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 6)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int HospitalId { get; set; }
}

public class BloodRequestDto
{
    public int RequestId { get; set; }
    public int HospitalId { get; set; }
    public string HospitalName { get; set; } = string.Empty;
    public string HospitalCity { get; set; } = string.Empty;
    public int BloodGroupId { get; set; }
    public string BloodGroupCode { get; set; } = string.Empty;
    public int UnitsRequired { get; set; }
    public int UnitsFulfilled { get; set; }
    public RequestUrgency UrgencyLevel { get; set; }
    public RequestStatus Status { get; set; }
    public DateTime RequiredByDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateBloodRequestDto : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int HospitalId { get; set; }

    [Range(1, 8)]
    public int BloodGroupId { get; set; }

    [Range(1, 50)]
    public int UnitsRequired { get; set; } = 1;

    public RequestUrgency UrgencyLevel { get; set; } = RequestUrgency.Normal;

    [Required]
    public DateTime RequiredByDate { get; set; } = DateTime.Today.AddDays(1);

    [StringLength(300)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (RequiredByDate.Date < DateTime.Today)
        {
            yield return new ValidationResult("RequiredByDate cannot be in the past.", new[] { nameof(RequiredByDate) });
        }
    }
}

public class DonationCampDto
{
    public int CampId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Venue { get; set; } = string.Empty;
    public DateTime CampDate { get; set; }
    public int TargetUnits { get; set; }
    public CampStatus Status { get; set; }
    public int RegisteredDonorsCount { get; set; }
    public IReadOnlyList<CampRegistrationDto> Registrations { get; set; } = Array.Empty<CampRegistrationDto>();
}

public class CampRegistrationDto
{
    public int CampRegistrationId { get; set; }
    public int DonorId { get; set; }
    public string DonorName { get; set; } = string.Empty;
    public string BloodGroupCode { get; set; } = string.Empty;
    public string DonorCity { get; set; } = string.Empty;
    public DateTime RegisteredAt { get; set; }
    public AttendanceStatus AttendanceStatus { get; set; }
}

public class CreateCampDto : IValidatableObject
{
    [Required]
    [StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(80, MinimumLength = 2)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 3)]
    public string Venue { get; set; } = string.Empty;

    [Required]
    public DateTime CampDate { get; set; } = DateTime.Today.AddDays(7);

    [Range(10, 1000)]
    public int TargetUnits { get; set; } = 50;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CampDate.Date < DateTime.Today)
        {
            yield return new ValidationResult("CampDate cannot be in the past.", new[] { nameof(CampDate) });
        }
    }
}

public class RegisterForCampDto
{
    [Range(1, int.MaxValue)]
    public int DonorId { get; set; }
}
