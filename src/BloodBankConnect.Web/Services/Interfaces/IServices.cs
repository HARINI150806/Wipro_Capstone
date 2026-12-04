using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Views;

namespace BloodBankConnect.Web.Services.Interfaces;

/// <summary>
/// Generic service result wrapper for operation outcomes.
/// </summary>
public class ServiceResult<T>
{
    public bool Succeeded { get; init; }
    public string Message { get; init; } = string.Empty;
    public T? Data { get; init; }

    public static ServiceResult<T> Ok(T data, string message = "") =>
        new() { Succeeded = true, Data = data, Message = message };

    public static ServiceResult<T> Fail(string message) =>
        new() { Succeeded = false, Message = message };
}

public class UrgentRequestEventArgs : EventArgs
{
    public BloodRequest Request { get; }
    public DateTime RaisedAtUtc { get; }

    public UrgentRequestEventArgs(BloodRequest request)
    {
        Request = request;
        RaisedAtUtc = DateTime.UtcNow;
    }
}

public interface IDonorService
{
    Task<IReadOnlyList<Donor>> GetAllDonorsAsync();
    Task<Donor?> GetDonorByIdAsync(int donorId);
    Task<bool> IsEmailAvailableAsync(string email, int? excludeDonorId = null);
    Task<Donor> RegisterDonorAsync(Donor donor, string? password = null);
    Task<IReadOnlyList<Donor>> FindEligibleDonorsAsync(string? city, int? bloodGroupId);
    bool IsDonorCurrentlyEligible(Donor donor, DateTime? asOfDate = null);
}

public interface IInventoryService
{
    Task<IReadOnlyList<BloodUnit>> GetAllUnitsAsync();
    Task<IReadOnlyList<BloodGroupStockSummary>> GetStockSummaryAsync();
    Task<BloodGroupStockSummary?> GetStockSummaryByCodeAsync(string groupCode);
    Task<BloodUnit> AddBloodUnitAsync(BloodUnit unit);
    Task<int> FlagExpiredUnitsAsync(DateTime? asOfDate = null);
    Task<int> GetAvailableCountForGroupAsync(int bloodGroupId);
}

public interface IRequestService
{
    event EventHandler<UrgentRequestEventArgs>? UrgentRequestRaised;
    Task<IReadOnlyList<BloodRequest>> GetAllRequestsAsync();
    Task<BloodRequest?> GetRequestByIdAsync(int requestId);
    Task<BloodRequest> CreateRequestAsync(BloodRequest request);
    Task<int> FulfillRequestAsync(int requestId);
}

public interface ICampService
{
    Task<IReadOnlyList<DonationCamp>> GetCampsAsync(int? year = null);
    Task<DonationCamp?> GetCampByIdAsync(int campId);
    Task<DonationCamp> CreateCampAsync(DonationCamp camp);
    Task<CampRegistration> RegisterDonorForCampAsync(int campId, int donorId);
}

public interface ICsvService
{
    byte[] ExportStockSummaryToCsv(IEnumerable<BloodGroupStockSummary> summaries);
    byte[] ExportDonorsToCsv(IEnumerable<Donor> donors);
    Task<IReadOnlyList<BloodUnit>> ParseBloodUnitsFromCsvAsync(Stream csvStream);
}

public interface IAuthService
{
    Task<UserAccount?> AuthenticateAsync(string email, string password);
    Task<UserAccount?> GetByIdAsync(int userAccountId);
    Task RegisterHospitalAsync(Hospital hospital, string email, string password);
}
