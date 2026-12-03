using System.Text.Json;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Enums;
using BloodBankConnect.InventoryService.Api.Data;
using BloodBankConnect.InventoryService.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace BloodBankConnect.InventoryService.Api.Services;

public interface IInventoryDomainService
{
    Task<IReadOnlyList<BloodGroupDto>> GetBloodGroupsAsync();
    Task<IReadOnlyList<BloodGroupStockSummaryDto>> GetStockSummaryAsync();
    Task<IReadOnlyList<BloodUnitDto>> GetAllUnitsAsync(string? groupCode = null);
    Task<BloodUnitDto> AddUnitAsync(CreateBloodUnitDto dto);
    Task<AllocateUnitsResponseDto> AllocateFefoAsync(AllocateUnitsRequestDto request);
    Task<ExpiryCheckResponseDto> FlagNearAndPastExpiryAsync(int nearExpiryDays = 7);
}

public class InventoryDomainService : IInventoryDomainService
{
    private const string StockSummaryCacheKey = "bloodbank:stock-summary";
    private readonly InventoryDbContext _db;
    private readonly IDistributedCache _cache;
    private readonly ILogger<InventoryDomainService> _logger;

    public InventoryDomainService(
        InventoryDbContext db,
        IDistributedCache cache,
        ILogger<InventoryDomainService> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IReadOnlyList<BloodGroupDto>> GetBloodGroupsAsync() =>
        await _db.BloodGroups
            .AsNoTracking()
            .OrderBy(bg => bg.BloodGroupId)
            .Select(bg => new BloodGroupDto
            {
                BloodGroupId = bg.BloodGroupId,
                GroupCode = bg.GroupCode,
                Description = bg.Description
            })
            .ToListAsync();

    /// <summary>
    /// Frequently-read blood group stock summary cached in Redis.
    /// </summary>
    public async Task<IReadOnlyList<BloodGroupStockSummaryDto>> GetStockSummaryAsync()
    {
        try
        {
            var cachedJson = await _cache.GetStringAsync(StockSummaryCacheKey);
            if (!string.IsNullOrEmpty(cachedJson))
            {
                var cached = JsonSerializer.Deserialize<List<BloodGroupStockSummaryDto>>(cachedJson);
                if (cached is not null)
                {
                    _logger.LogDebug("Stock summary served from distributed cache.");
                    return cached;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis cache read failed; falling back to InventoryDb.");
        }

        var groups = await _db.BloodGroups.AsNoTracking().OrderBy(g => g.BloodGroupId).ToListAsync();
        var units = await _db.BloodUnits.AsNoTracking().ToListAsync();
        var today = DateTime.Today;

        var summary = groups.Select(g =>
        {
            var groupUnits = units.Where(u => u.BloodGroupId == g.BloodGroupId).ToList();
            return new BloodGroupStockSummaryDto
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
        }).ToList();

        try
        {
            await _cache.SetStringAsync(
                StockSummaryCacheKey,
                JsonSerializer.Serialize(summary),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis cache write failed.");
        }

        return summary;
    }

    public async Task<IReadOnlyList<BloodUnitDto>> GetAllUnitsAsync(string? groupCode = null)
    {
        var query = _db.BloodUnits.Include(u => u.BloodGroup).AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(groupCode))
        {
            var normalized = groupCode.Trim().ToUpperInvariant();
            query = query.Where(u => u.BloodGroup != null && u.BloodGroup.GroupCode.ToUpper() == normalized);
        }

        return await query
            .OrderBy(u => u.ExpiryDate)
            .Select(u => new BloodUnitDto
            {
                BloodUnitId = u.BloodUnitId,
                UnitCode = u.UnitCode,
                BloodGroupId = u.BloodGroupId,
                BloodGroupCode = u.BloodGroup != null ? u.BloodGroup.GroupCode : string.Empty,
                DonorId = u.DonorId,
                DonationCampId = u.DonationCampId,
                AllocatedRequestId = u.AllocatedRequestId,
                VolumeMl = u.VolumeMl,
                CollectionDate = u.CollectionDate,
                ExpiryDate = u.ExpiryDate,
                Status = u.Status
            })
            .ToListAsync();
    }

    public async Task<BloodUnitDto> AddUnitAsync(CreateBloodUnitDto dto)
    {
        var code = dto.UnitCode.Trim().ToUpperInvariant();
        if (await _db.BloodUnits.AnyAsync(u => u.UnitCode == code))
        {
            throw new InvalidOperationException($"Unit code '{code}' already exists.");
        }

        var group = await _db.BloodGroups.FirstOrDefaultAsync(g => g.BloodGroupId == dto.BloodGroupId)
            ?? throw new ArgumentException($"Invalid BloodGroupId {dto.BloodGroupId}.");

        var entity = new BloodUnitEntity
        {
            UnitCode = code,
            BloodGroupId = dto.BloodGroupId,
            DonorId = dto.DonorId,
            DonationCampId = dto.DonationCampId,
            VolumeMl = dto.VolumeMl,
            CollectionDate = dto.CollectionDate.Date,
            ExpiryDate = dto.ExpiryDate.Date,
            Status = dto.ExpiryDate.Date < DateTime.Today ? BloodUnitStatus.Expired : BloodUnitStatus.Available
        };

        _db.BloodUnits.Add(entity);
        await _db.SaveChangesAsync();
        await InvalidateSummaryCacheAsync();

        return new BloodUnitDto
        {
            BloodUnitId = entity.BloodUnitId,
            UnitCode = entity.UnitCode,
            BloodGroupId = entity.BloodGroupId,
            BloodGroupCode = group.GroupCode,
            DonorId = entity.DonorId,
            DonationCampId = entity.DonationCampId,
            VolumeMl = entity.VolumeMl,
            CollectionDate = entity.CollectionDate,
            ExpiryDate = entity.ExpiryDate,
            Status = entity.Status
        };
    }

    public async Task<AllocateUnitsResponseDto> AllocateFefoAsync(AllocateUnitsRequestDto request)
    {
        var today = DateTime.Today;
        var candidates = await _db.BloodUnits
            .Where(u => u.BloodGroupId == request.BloodGroupId
                     && u.Status == BloodUnitStatus.Available
                     && u.ExpiryDate.Date >= today)
            .OrderBy(u => u.ExpiryDate)
            .ThenBy(u => u.BloodUnitId)
            .Take(request.UnitsNeeded)
            .ToListAsync();

        foreach (var unit in candidates)
        {
            unit.Status = BloodUnitStatus.Allocated;
            unit.AllocatedRequestId = request.RequestId;
        }

        if (candidates.Count > 0)
        {
            await _db.SaveChangesAsync();
            await InvalidateSummaryCacheAsync();
        }

        return new AllocateUnitsResponseDto
        {
            AllocatedCount = candidates.Count,
            AllocatedUnitCodes = candidates.Select(c => c.UnitCode).ToList()
        };
    }

    public async Task<ExpiryCheckResponseDto> FlagNearAndPastExpiryAsync(int nearExpiryDays = 7)
    {
        var today = DateTime.Today;
        var nearCutoff = today.AddDays(nearExpiryDays);

        var availableUnits = await _db.BloodUnits
            .Where(u => u.Status == BloodUnitStatus.Available)
            .ToListAsync();

        var expired = availableUnits.Where(u => u.ExpiryDate.Date < today).ToList();
        foreach (var unit in expired)
        {
            unit.Status = BloodUnitStatus.Expired;
        }

        if (expired.Count > 0)
        {
            await _db.SaveChangesAsync();
            await InvalidateSummaryCacheAsync();
        }

        var nearingExpiry = availableUnits
            .Where(u => u.ExpiryDate.Date >= today && u.ExpiryDate.Date <= nearCutoff)
            .Select(u => u.UnitCode)
            .ToList();

        return new ExpiryCheckResponseDto
        {
            ExpiredUnitsFlagged = expired.Count,
            NearingExpiryUnitsCount = nearingExpiry.Count,
            NearingExpiryUnitCodes = nearingExpiry
        };
    }

    private async Task InvalidateSummaryCacheAsync()
    {
        try
        {
            await _cache.RemoveAsync(StockSummaryCacheKey);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis cache invalidation failed.");
        }
    }
}
