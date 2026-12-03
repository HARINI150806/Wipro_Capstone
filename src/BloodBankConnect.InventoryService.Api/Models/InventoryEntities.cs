using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Contracts.Enums;

namespace BloodBankConnect.InventoryService.Api.Models;

public class BloodGroupEntity
{
    public int BloodGroupId { get; set; }

    [Required, StringLength(5)]
    public string GroupCode { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Description { get; set; } = string.Empty;

    public ICollection<BloodUnitEntity> BloodUnits { get; set; } = new List<BloodUnitEntity>();
}

public class BloodUnitEntity
{
    public int BloodUnitId { get; set; }

    [Required, StringLength(30)]
    public string UnitCode { get; set; } = string.Empty;

    public int BloodGroupId { get; set; }
    public BloodGroupEntity? BloodGroup { get; set; }

    public int DonorId { get; set; }
    public int? DonationCampId { get; set; }
    public int? AllocatedRequestId { get; set; }
    public int VolumeMl { get; set; } = 450;
    public DateTime CollectionDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public BloodUnitStatus Status { get; set; } = BloodUnitStatus.Available;
}
