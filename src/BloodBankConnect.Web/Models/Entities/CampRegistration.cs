using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Web.Models.Enums;

namespace BloodBankConnect.Web.Models.Entities;

/// <summary>
/// Additional Supporting Entity (M:N join entity between Donor and DonationCamp).
/// </summary>
public class CampRegistration
{
    public int CampRegistrationId { get; set; }

    [Required]
    public int DonorId { get; set; }
    public Donor? Donor { get; set; }

    [Required]
    public int CampId { get; set; }
    public DonationCamp? DonationCamp { get; set; }

    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;

    [Required]
    public AttendanceStatus AttendanceStatus { get; set; } = AttendanceStatus.Registered;
}
