using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Validation;

namespace BloodBankConnect.Web.Models.Entities;

/// <summary>
/// Core Entity 3: Individual blood bag stored in inventory.
/// </summary>
public class BloodUnit
{
    public int BloodUnitId { get; set; }

    [Required]
    [StringLength(30)]
    [Display(Name = "Unit Code")]
    public string UnitCode { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Blood Group")]
    public int BloodGroupId { get; set; }
    public BloodGroup? BloodGroup { get; set; }

    [Required]
    [Display(Name = "Donor")]
    public int DonorId { get; set; }
    public Donor? Donor { get; set; }

    [Display(Name = "Donation Camp")]
    public int? DonationCampId { get; set; }
    public DonationCamp? DonationCamp { get; set; }

    [Display(Name = "Allocated Request")]
    public int? AllocatedRequestId { get; set; }
    public BloodRequest? AllocatedRequest { get; set; }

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

    [Required]
    public BloodUnitStatus Status { get; set; } = BloodUnitStatus.Available;
}
