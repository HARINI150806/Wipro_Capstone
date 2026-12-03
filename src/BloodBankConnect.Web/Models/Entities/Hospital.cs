using System.ComponentModel.DataAnnotations;

namespace BloodBankConnect.Web.Models.Entities;

/// <summary>
/// Core Entity 4: Registered hospital placing blood requests.
/// </summary>
public class Hospital
{
    public int HospitalId { get; set; }

    [Required]
    [StringLength(150)]
    [Display(Name = "Hospital Name")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    [Display(Name = "License Number")]
    public string LicenseNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(80)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(250)]
    public string Address { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(20)]
    [Display(Name = "Contact Phone")]
    public string ContactPhone { get; set; } = string.Empty;

    public int? UserAccountId { get; set; }
    public UserAccount? UserAccount { get; set; }

    public ICollection<BloodRequest> Requests { get; set; } = new List<BloodRequest>();
}
