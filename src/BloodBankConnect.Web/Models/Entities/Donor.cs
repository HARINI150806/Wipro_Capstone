using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace BloodBankConnect.Web.Models.Entities;

/// <summary>
/// Core Entity 2: Registered blood donor with IValidatableObject eligibility rules.
/// </summary>
public class Donor : IValidatableObject
{
    public const int MinimumAge = 18;
    public const int MaximumAge = 65;
    public const int CooldownDays = 90;

    public int DonorId { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 2)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    [Remote(action: "IsEmailAvailable", controller: "Donors", AdditionalFields = nameof(DonorId), ErrorMessage = "A donor with this email is already registered.")]
    public string Email { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Date of Birth")]
    public DateTime DateOfBirth { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Last Donation Date")]
    public DateTime? LastDonationDate { get; set; }

    [Required]
    [StringLength(80, MinimumLength = 2)]
    public string City { get; set; } = string.Empty;

    [Display(Name = "Eligible to Donate")]
    public bool IsEligible { get; set; } = true;

    [Required]
    [Display(Name = "Blood Group")]
    public int BloodGroupId { get; set; }
    public BloodGroup? BloodGroup { get; set; }

    public int? UserAccountId { get; set; }
    public UserAccount? UserAccount { get; set; }

    public ICollection<BloodUnit> DonatedUnits { get; set; } = new List<BloodUnit>();
    public ICollection<CampRegistration> CampRegistrations { get; set; } = new List<CampRegistration>();

    public int CalculateAge(DateTime? asOfDate = null)
    {
        var today = (asOfDate ?? DateTime.Today).Date;
        var age = today.Year - DateOfBirth.Date.Year;
        if (DateOfBirth.Date > today.AddYears(-age))
        {
            age--;
        }
        return age;
    }

    public bool MeetsCooldownRule(DateTime? asOfDate = null)
    {
        if (!LastDonationDate.HasValue)
        {
            return true;
        }

        var today = (asOfDate ?? DateTime.Today).Date;
        return (today - LastDonationDate.Value.Date).TotalDays >= CooldownDays;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var today = DateTime.Today;
        var age = CalculateAge(today);

        if (DateOfBirth.Date > today)
        {
            yield return new ValidationResult(
                "Date of birth cannot be in the future.",
                new[] { nameof(DateOfBirth) });
        }
        else if (age < MinimumAge || age > MaximumAge)
        {
            yield return new ValidationResult(
                $"Donor age must be between {MinimumAge} and {MaximumAge} years (current age: {age}).",
                new[] { nameof(DateOfBirth) });
        }

        if (LastDonationDate.HasValue)
        {
            var lastDate = LastDonationDate.Value.Date;
            if (lastDate > today)
            {
                yield return new ValidationResult(
                    "Last donation date cannot be in the future.",
                    new[] { nameof(LastDonationDate) });
            }
            else if (lastDate < DateOfBirth.Date.AddYears(MinimumAge))
            {
                yield return new ValidationResult(
                    $"Last donation date cannot be earlier than the donor's {MinimumAge}th birthday.",
                    new[] { nameof(LastDonationDate) });
            }
            else if (IsEligible && (today - lastDate).TotalDays < CooldownDays)
            {
                var daysRemaining = CooldownDays - (int)(today - lastDate).TotalDays;
                yield return new ValidationResult(
                    $"Donor donated within the last {CooldownDays} days and is not yet eligible ({daysRemaining} days remaining). Uncheck 'Eligible to Donate' to register during cooldown.",
                    new[] { nameof(LastDonationDate), nameof(IsEligible) });
            }
        }
    }
}
