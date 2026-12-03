using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Validation;

namespace BloodBankConnect.Web.Models.Entities;

/// <summary>
/// Core Entity 5: Hospital blood request (named BloodRequest in C# to avoid ControllerBase.Request collision; mapped to Requests table).
/// </summary>
public class BloodRequest
{
    public int RequestId { get; set; }

    [Required]
    [Display(Name = "Hospital")]
    public int HospitalId { get; set; }
    public Hospital? Hospital { get; set; }

    [Required]
    [Display(Name = "Blood Group")]
    public int BloodGroupId { get; set; }
    public BloodGroup? BloodGroup { get; set; }

    [Required]
    [Range(1, 50, ErrorMessage = "Units required must be between 1 and 50.")]
    [Display(Name = "Units Required")]
    public int UnitsRequired { get; set; }

    [Range(0, 50)]
    [Display(Name = "Units Fulfilled")]
    public int UnitsFulfilled { get; set; }

    [Required]
    [Display(Name = "Urgency Level")]
    public RequestUrgency UrgencyLevel { get; set; } = RequestUrgency.Normal;

    [Required]
    public RequestStatus Status { get; set; } = RequestStatus.Pending;

    [Required]
    [DataType(DataType.Date)]
    [FutureOrTodayDate]
    [Display(Name = "Required By Date")]
    public DateTime RequiredByDate { get; set; } = DateTime.Today.AddDays(1);

    [StringLength(300)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<BloodUnit> AllocatedUnits { get; set; } = new List<BloodUnit>();

    public int RemainingUnits => Math.Max(0, UnitsRequired - UnitsFulfilled);
}
