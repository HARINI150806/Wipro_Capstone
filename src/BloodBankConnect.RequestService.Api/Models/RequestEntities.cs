using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Contracts.Enums;

namespace BloodBankConnect.RequestService.Api.Models;

public class HospitalEntity
{
    public int HospitalId { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string LicenseNumber { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string City { get; set; } = string.Empty;

    [Required, StringLength(250)]
    public string Address { get; set; } = string.Empty;

    [Required, Phone, StringLength(20)]
    public string ContactPhone { get; set; } = string.Empty;

    public ICollection<BloodRequestEntity> Requests { get; set; } = new List<BloodRequestEntity>();
}

public class BloodRequestEntity
{
    public int RequestId { get; set; }
    public int HospitalId { get; set; }
    public HospitalEntity? Hospital { get; set; }
    public int BloodGroupId { get; set; }

    [Required, StringLength(5)]
    public string BloodGroupCode { get; set; } = string.Empty;

    public int UnitsRequired { get; set; }
    public int UnitsFulfilled { get; set; }
    public RequestUrgency UrgencyLevel { get; set; } = RequestUrgency.Normal;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public DateTime RequiredByDate { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int RemainingUnits => Math.Max(0, UnitsRequired - UnitsFulfilled);
}
