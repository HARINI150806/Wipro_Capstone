using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Models.Views;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;

namespace BloodBankConnect.Web.Services.Implementations;

public class InventoryService : IInventoryService
{
    private readonly IBloodUnitRepository _bloodUnitRepository;
    private readonly IRepository<BloodGroup> _bloodGroupRepository;

    public InventoryService(
        IBloodUnitRepository bloodUnitRepository,
        IRepository<BloodGroup> bloodGroupRepository)
    {
        _bloodUnitRepository = bloodUnitRepository;
        _bloodGroupRepository = bloodGroupRepository;
    }

    public Task<IReadOnlyList<BloodUnit>> GetAllUnitsAsync() =>
        _bloodUnitRepository.GetAllWithDetailsAsync();

    public async Task<IReadOnlyList<BloodGroupStockSummary>> GetStockSummaryAsync()
    {
        try
        {
            return await _bloodUnitRepository.GetStockSummaryFromViewAsync();
        }
        catch
        {
            // Fallback aggregation if view is unavailable (e.g., non-SQL-Server test context)
            var groups = await _bloodGroupRepository.GetAllAsync();
            var units = await _bloodUnitRepository.GetAllAsync();
            var today = DateTime.Today;

            return groups.Select(g =>
            {
                var groupUnits = units.Where(u => u.BloodGroupId == g.BloodGroupId).ToList();
                return new BloodGroupStockSummary
                {
                    BloodGroupId = g.BloodGroupId,
                    GroupCode = g.GroupCode,
                    Description = g.Description,
                    TotalUnits = groupUnits.Count,
                    AvailableUnits = groupUnits.Count(u => u.Status == BloodUnitStatus.Available && u.ExpiryDate.Date >= today),
                    AllocatedUnits = groupUnits.Count(u => u.Status == BloodUnitStatus.Allocated),
                    ExpiringSoonUnits = groupUnits.Count(u => u.Status == BloodUnitStatus.Available && u.ExpiryDate.Date >= today && u.ExpiryDate.Date <= today.AddDays(7)),
                    ExpiredUnits = groupUnits.Count(u => u.Status == BloodUnitStatus.Expired || (u.Status == BloodUnitStatus.Available && u.ExpiryDate.Date < today))
                };
            }).OrderBy(s => s.BloodGroupId).ToList();
        }
    }

    public async Task<BloodGroupStockSummary?> GetStockSummaryByCodeAsync(string groupCode)
    {
        var summaries = await GetStockSummaryAsync();
        return summaries.FirstOrDefault(s =>
            s.GroupCode.Equals(groupCode.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public async Task<BloodUnit> AddBloodUnitAsync(BloodUnit unit)
    {
        if (unit.ExpiryDate.Date <= unit.CollectionDate.Date)
        {
            throw new ArgumentException("Expiry date must be later than collection date.");
        }

        var existing = await _bloodUnitRepository.GetByUnitCodeAsync(unit.UnitCode.Trim());
        if (existing is not null)
        {
            throw new DuplicateEntityException($"Blood unit code '{unit.UnitCode}' already exists.");
        }

        unit.UnitCode = unit.UnitCode.Trim().ToUpperInvariant();
        if (unit.ExpiryDate.Date < DateTime.Today)
        {
            unit.Status = BloodUnitStatus.Expired;
        }

        await _bloodUnitRepository.AddAsync(unit);
        await _bloodUnitRepository.SaveChangesAsync();
        return unit;
    }

    public async Task<int> FlagExpiredUnitsAsync(DateTime? asOfDate = null)
    {
        var cutoff = (asOfDate ?? DateTime.Today).Date;
        var allUnits = await _bloodUnitRepository.GetAllAsync();
        var toExpire = allUnits
            .Where(u => u.Status == BloodUnitStatus.Available && u.ExpiryDate.Date < cutoff)
            .ToList();

        foreach (var unit in toExpire)
        {
            unit.Status = BloodUnitStatus.Expired;
            _bloodUnitRepository.Update(unit);
        }

        if (toExpire.Count > 0)
        {
            await _bloodUnitRepository.SaveChangesAsync();
        }

        return toExpire.Count;
    }

    public async Task<int> GetAvailableCountForGroupAsync(int bloodGroupId)
    {
        var units = await _bloodUnitRepository.GetAvailableUnitsFefoAsync(bloodGroupId, DateTime.Today);
        return units.Count;
    }
}
