namespace BloodBankConnect.Web.Models.Views;

/// <summary>
/// Keyless entity mapped to SQL View vw_BloodGroupStockSummary.
/// </summary>
public class BloodGroupStockSummary
{
    public int BloodGroupId { get; set; }
    public string GroupCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int TotalUnits { get; set; }
    public int AvailableUnits { get; set; }
    public int AllocatedUnits { get; set; }
    public int ExpiringSoonUnits { get; set; }
    public int ExpiredUnits { get; set; }
}
