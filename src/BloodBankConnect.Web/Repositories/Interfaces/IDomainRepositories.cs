using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Views;

namespace BloodBankConnect.Web.Repositories.Interfaces;

public interface IDonorRepository : IRepository<Donor>
{
    Task<IReadOnlyList<Donor>> GetAllWithBloodGroupAsync();
    Task<Donor?> GetByIdWithDetailsAsync(int donorId);
    Task<Donor?> GetByEmailAsync(string email);
    Task<IReadOnlyList<Donor>> FindByCityAndBloodGroupAsync(string? city, int? bloodGroupId);
}

public interface IBloodUnitRepository : IRepository<BloodUnit>
{
    Task<IReadOnlyList<BloodUnit>> GetAllWithDetailsAsync();
    Task<IReadOnlyList<BloodGroupStockSummary>> GetStockSummaryFromViewAsync();
    Task<IReadOnlyList<BloodUnit>> GetAvailableUnitsFefoAsync(int bloodGroupId, DateTime asOfDate);
    Task<BloodUnit?> GetByUnitCodeAsync(string unitCode);
}

public interface IRequestRepository : IRepository<BloodRequest>
{
    Task<IReadOnlyList<BloodRequest>> GetAllWithDetailsAsync();
    Task<BloodRequest?> GetByIdWithDetailsAsync(int requestId);
    Task<int> FulfillWithStoredProcedureAsync(int requestId);
    bool IsSqlServerRelational();
}

public interface IDonationCampRepository : IRepository<DonationCamp>
{
    Task<IReadOnlyList<DonationCamp>> GetAllWithRegistrationsAsync(int? year = null);
    Task<DonationCamp?> GetByIdWithRegistrationsAsync(int campId);
    Task<CampRegistration?> GetRegistrationAsync(int donorId, int campId);
    Task AddRegistrationAsync(CampRegistration registration);
}
