using System.ComponentModel.DataAnnotations;

namespace BloodBankConnect.Web.Models.Entities;

/// <summary>
/// Core Entity 1: Master blood group (ABO / Rh).
/// </summary>
public class BloodGroup
{
    public int BloodGroupId { get; set; }

    [Required]
    [StringLength(5)]
    [Display(Name = "Blood Group")]
    public string GroupCode { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Description { get; set; } = string.Empty;

    public ICollection<Donor> Donors { get; set; } = new List<Donor>();
    public ICollection<BloodUnit> BloodUnits { get; set; } = new List<BloodUnit>();
    public ICollection<BloodRequest> Requests { get; set; } = new List<BloodRequest>();
}
