using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Models.Views;
using BloodBankConnect.Web.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BloodBankConnect.Web.ViewModels;

public class LoginViewModel
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class RegisterHospitalViewModel
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    [Display(Name = "Hospital Name")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 3)]
    [Display(Name = "License Number")]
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
    [Display(Name = "Contact Phone")]
    public string ContactPhone { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    [Display(Name = "Login Email")]
    public string Email { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 6)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class DashboardViewModel
{
    public IReadOnlyList<BloodGroupStockSummary> StockSummaries { get; set; } = Array.Empty<BloodGroupStockSummary>();
    public int TotalDonors { get; set; }
    public int EligibleDonors { get; set; }
    public int PendingRequests { get; set; }
    public int UpcomingCamps { get; set; }
    public string? LastPreferredCity { get; set; }
}

public class AdminDashboardViewModel : DashboardViewModel
{
    public int ExpiringSoonUnits { get; set; }
    public IReadOnlyList<BloodRequest> OpenRequests { get; set; } = Array.Empty<BloodRequest>();
}

public class HospitalDashboardViewModel
{
    public string HospitalName { get; set; } = "Hospital Portal";
    public int? HospitalId { get; set; }
    public int OpenRequestsCount { get; set; }
    public int FulfilledRequestsCount { get; set; }
    public int TotalAvailableUnits { get; set; }
    public int EligibleDonorsCount { get; set; }
    public IReadOnlyList<BloodRequest> MyRequests { get; set; } = Array.Empty<BloodRequest>();
    public IReadOnlyList<BloodGroupStockSummary> StockSummaries { get; set; } = Array.Empty<BloodGroupStockSummary>();
}

public class DonorDashboardViewModel
{
    public Donor? Profile { get; set; }
    public bool IsCurrentlyEligible { get; set; }
    public int CooldownDaysRemaining { get; set; }
    public IReadOnlyList<DonationCamp> UpcomingCamps { get; set; } = Array.Empty<DonationCamp>();
}

public class DonorRegistrationViewModel : IValidatableObject
{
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
    public DateTime DateOfBirth { get; set; } = DateTime.Today.AddYears(-25);

    [DataType(DataType.Date)]
    [Display(Name = "Last Donation Date (optional)")]
    public DateTime? LastDonationDate { get; set; }

    [Required]
    [StringLength(80, MinimumLength = 2)]
    public string City { get; set; } = string.Empty;

    [Display(Name = "Eligible to Donate")]
    public bool IsEligible { get; set; } = true;

    [Required]
    [Display(Name = "Blood Group")]
    public int BloodGroupId { get; set; }

    [Required]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 6)]
    [Display(Name = "Account Password")]
    public string Password { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public IEnumerable<SelectListItem> BloodGroups { get; set; } = Enumerable.Empty<SelectListItem>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var tempDonor = new Donor
        {
            DonorId = DonorId,
            FullName = FullName,
            Email = Email,
            Phone = Phone,
            DateOfBirth = DateOfBirth,
            LastDonationDate = LastDonationDate,
            City = City,
            IsEligible = IsEligible,
            BloodGroupId = BloodGroupId
        };

        return tempDonor.Validate(validationContext);
    }
}

public class AddBloodUnitViewModel
{
    [Required]
    [StringLength(30)]
    [Display(Name = "Unit Code")]
    public string UnitCode { get; set; } = $"BU-{DateTime.Today:yyyy}-{Random.Shared.Next(1000, 9999)}";

    [Required]
    [Display(Name = "Blood Group")]
    public int BloodGroupId { get; set; }

    [Required]
    [Display(Name = "Donor")]
    public int DonorId { get; set; }

    [Display(Name = "Donation Camp (optional)")]
    public int? DonationCampId { get; set; }

    [Required]
    [ValidUnitVolume(250, 500)]
    [Display(Name = "Volume (ml)")]
    public int VolumeMl { get; set; } = 450;

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Collection Date")]
    public DateTime CollectionDate { get; set; } = DateTime.Today;

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Expiry Date")]
    public DateTime ExpiryDate { get; set; } = DateTime.Today.AddDays(35);

    public IEnumerable<SelectListItem> BloodGroups { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Donors { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Camps { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class CreateRequestViewModel
{
    [Required]
    [Display(Name = "Hospital")]
    public int HospitalId { get; set; }

    [Required]
    [Display(Name = "Blood Group")]
    public int BloodGroupId { get; set; }

    [Required]
    [Range(1, 50)]
    [Display(Name = "Units Required")]
    public int UnitsRequired { get; set; } = 1;

    [Required]
    [Display(Name = "Urgency Level")]
    public RequestUrgency UrgencyLevel { get; set; } = RequestUrgency.Normal;

    [Required]
    [DataType(DataType.Date)]
    [FutureOrTodayDate]
    [Display(Name = "Required By Date")]
    public DateTime RequiredByDate { get; set; } = DateTime.Today.AddDays(1);

    [StringLength(300)]
    public string? Notes { get; set; }

    public IEnumerable<SelectListItem> Hospitals { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> BloodGroups { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class AvailabilityMatchViewModel
{
    public int BloodGroupId { get; set; }
    public string GroupCode { get; set; } = string.Empty;
    public string? City { get; set; }
    public int AvailableStockUnits { get; set; }
    public IReadOnlyList<Donor> EligibleDonors { get; set; } = Array.Empty<Donor>();
}

public class CampDetailsViewModel
{
    public DonationCamp Camp { get; set; } = new();
    public int SelectedDonorId { get; set; }
    public IEnumerable<SelectListItem> Donors { get; set; } = Enumerable.Empty<SelectListItem>();
}
