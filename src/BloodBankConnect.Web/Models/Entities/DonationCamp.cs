using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Validation;

namespace BloodBankConnect.Web.Models.Entities;

/// <summary>
/// Core Entity 6: Scheduled blood donation camp.
/// </summary>
public class DonationCamp
{
    public int CampId { get; set; }

    [Required]
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(80)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Venue { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Date)]
    [FutureOrTodayDate]
    [Display(Name = "Camp Date")]
    public DateTime CampDate { get; set; } = DateTime.Today.AddDays(7);

    [Required]
    [Range(10, 1000)]
    [Display(Name = "Target Units")]
    public int TargetUnits { get; set; } = 50;

    [Required]
    public CampStatus Status { get; set; } = CampStatus.Scheduled;

    public ICollection<CampRegistration> Registrations { get; set; } = new List<CampRegistration>();
    public ICollection<BloodUnit> CollectedUnits { get; set; } = new List<BloodUnit>();
}
