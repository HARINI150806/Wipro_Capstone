using System.Data;
using BloodBankConnect.Web.Data;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Models.Views;
using BloodBankConnect.Web.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.Web.Repositories.Implementations;

public class DonorRepository : Repository<Donor>, IDonorRepository
{
    public DonorRepository(BloodBankDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Donor>> GetAllWithBloodGroupAsync() =>
        await Context.Donors
            .Include(d => d.BloodGroup)
            .OrderBy(d => d.FullName)
            .AsNoTracking()
            .ToListAsync();

    public async Task<Donor?> GetByIdWithDetailsAsync(int donorId) =>
        await Context.Donors
            .Include(d => d.BloodGroup)
            .Include(d => d.CampRegistrations)
                .ThenInclude(cr => cr.DonationCamp)
            .FirstOrDefaultAsync(d => d.DonorId == donorId);

    public async Task<Donor?> GetByEmailAsync(string email) =>
        await Context.Donors
            .Include(d => d.BloodGroup)
            .FirstOrDefaultAsync(d => d.Email.ToLower() == email.ToLower());

    public async Task<IReadOnlyList<Donor>> FindByCityAndBloodGroupAsync(string? city, int? bloodGroupId)
    {
        var query = Context.Donors
            .Include(d => d.BloodGroup)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(city))
        {
            var normalizedCity = city.Trim().ToLower();
            query = query.Where(d => d.City.ToLower().Contains(normalizedCity));
        }

        if (bloodGroupId.HasValue && bloodGroupId.Value > 0)
        {
            query = query.Where(d => d.BloodGroupId == bloodGroupId.Value);
        }

        return await query.OrderBy(d => d.FullName).ToListAsync();
    }
}

public class BloodUnitRepository : Repository<BloodUnit>, IBloodUnitRepository
{
    public BloodUnitRepository(BloodBankDbContext context) : base(context) { }

    public async Task<IReadOnlyList<BloodUnit>> GetAllWithDetailsAsync() =>
        await Context.BloodUnits
            .Include(bu => bu.BloodGroup)
            .Include(bu => bu.Donor)
            .Include(bu => bu.DonationCamp)
            .OrderBy(bu => bu.ExpiryDate)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IReadOnlyList<BloodGroupStockSummary>> GetStockSummaryFromViewAsync() =>
        await Context.StockSummaries
            .OrderBy(s => s.BloodGroupId)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IReadOnlyList<BloodUnit>> GetAvailableUnitsFefoAsync(int bloodGroupId, DateTime asOfDate) =>
        await Context.BloodUnits
            .Where(bu => bu.BloodGroupId == bloodGroupId
                      && bu.Status == BloodUnitStatus.Available
                      && bu.ExpiryDate.Date >= asOfDate.Date)
            .OrderBy(bu => bu.ExpiryDate)
            .ThenBy(bu => bu.BloodUnitId)
            .ToListAsync();

    public async Task<BloodUnit?> GetByUnitCodeAsync(string unitCode) =>
        await Context.BloodUnits.FirstOrDefaultAsync(bu => bu.UnitCode == unitCode);
}

public class RequestRepository : Repository<BloodRequest>, IRequestRepository
{
    public RequestRepository(BloodBankDbContext context) : base(context) { }

    public async Task<IReadOnlyList<BloodRequest>> GetAllWithDetailsAsync() =>
        await Context.Requests
            .Include(r => r.Hospital)
            .Include(r => r.BloodGroup)
            .OrderByDescending(r => r.UrgencyLevel)
            .ThenBy(r => r.RequiredByDate)
            .AsNoTracking()
            .ToListAsync();

    public async Task<BloodRequest?> GetByIdWithDetailsAsync(int requestId) =>
        await Context.Requests
            .Include(r => r.Hospital)
            .Include(r => r.BloodGroup)
            .Include(r => r.AllocatedUnits)
            .FirstOrDefaultAsync(r => r.RequestId == requestId);

    public bool IsSqlServerRelational() => Context.Database.IsSqlServer();

    public async Task<int> FulfillWithStoredProcedureAsync(int requestId)
    {
        var reqParam = new SqlParameter("@RequestId", SqlDbType.Int) { Value = requestId };
        var outParam = new SqlParameter("@AllocatedCount", SqlDbType.Int)
        {
            Direction = ParameterDirection.Output
        };

        await Context.Database.ExecuteSqlRawAsync(
            "EXEC dbo.sp_FulfillBloodRequest @RequestId, @AllocatedCount OUTPUT",
            reqParam,
            outParam);

        return outParam.Value is int count ? count : 0;
    }
}

public class DonationCampRepository : Repository<DonationCamp>, IDonationCampRepository
{
    public DonationCampRepository(BloodBankDbContext context) : base(context) { }

    public async Task<IReadOnlyList<DonationCamp>> GetAllWithRegistrationsAsync(int? year = null)
    {
        var query = Context.DonationCamps
            .Include(c => c.Registrations)
                .ThenInclude(r => r.Donor)
            .AsNoTracking()
            .AsQueryable();

        if (year.HasValue)
        {
            query = query.Where(c => c.CampDate.Year == year.Value);
        }

        return await query.OrderBy(c => c.CampDate).ToListAsync();
    }

    public async Task<DonationCamp?> GetByIdWithRegistrationsAsync(int campId) =>
        await Context.DonationCamps
            .Include(c => c.Registrations)
                .ThenInclude(r => r.Donor)
                    .ThenInclude(d => d!.BloodGroup)
            .FirstOrDefaultAsync(c => c.CampId == campId);

    public async Task<CampRegistration?> GetRegistrationAsync(int donorId, int campId) =>
        await Context.CampRegistrations
            .FirstOrDefaultAsync(cr => cr.DonorId == donorId && cr.CampId == campId);

    public async Task AddRegistrationAsync(CampRegistration registration) =>
        await Context.CampRegistrations.AddAsync(registration);
}
