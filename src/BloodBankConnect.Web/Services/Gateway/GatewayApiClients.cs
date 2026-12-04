using System.Linq.Expressions;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Views;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;
using EntityEnums = BloodBankConnect.Web.Models.Enums;
using ContractEnums = BloodBankConnect.Contracts.Enums;

namespace BloodBankConnect.Web.Services.Gateway;

public class GatewayBearerTokenHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public GatewayBearerTokenHandler(IHttpContextAccessor httpContextAccessor) =>
        _httpContextAccessor = httpContextAccessor;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        var token = httpContext?.Session.GetString("JwtToken")
            ?? httpContext?.User.FindFirst("JwtToken")?.Value;

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return base.SendAsync(request, cancellationToken);
    }
}

public class GatewayAuthService : IAuthService
{
    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public GatewayAuthService(HttpClient httpClient, IHttpContextAccessor httpContextAccessor)
    {
        _httpClient = httpClient;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<UserAccount?> AuthenticateAsync(string email, string password)
    {
        var response = await _httpClient.PostAsJsonAsync("gateway/auth/login", new LoginRequestDto
        {
            Email = email,
            Password = password
        });

        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var loginResult = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
        if (loginResult is null) return null;

        _httpContextAccessor.HttpContext?.Session.SetString("JwtToken", loginResult.Token);

        return new UserAccount
        {
            UserAccountId = 1,
            Email = loginResult.Email,
            FullName = loginResult.FullName,
            Role = Enum.TryParse<EntityEnums.UserRole>(loginResult.Role, out var role) ? role : EntityEnums.UserRole.Donor,
            Donor = loginResult.DonorId.HasValue ? new Donor { DonorId = loginResult.DonorId.Value } : null,
            Hospital = loginResult.HospitalId.HasValue ? new Hospital { HospitalId = loginResult.HospitalId.Value } : null
        };
    }

    public Task<UserAccount?> GetByIdAsync(int userAccountId) => Task.FromResult<UserAccount?>(null);

    public async Task RegisterHospitalAsync(Hospital hospital, string email, string password)
    {
        var payload = new RegisterHospitalDto
        {
            Name = hospital.Name,
            LicenseNumber = hospital.LicenseNumber,
            City = hospital.City,
            Address = hospital.Address,
            ContactPhone = hospital.ContactPhone,
            Email = email,
            Password = password
        };

        var response = await _httpClient.PostAsJsonAsync("gateway/requests/hospitals", payload);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new DuplicateEntityException("A hospital with this license number or email already exists.");
        }

        response.EnsureSuccessStatusCode();
    }
}

public class GatewayDonorService : IDonorService
{
    private readonly HttpClient _httpClient;

    public GatewayDonorService(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<IReadOnlyList<Donor>> GetAllDonorsAsync()
    {
        var response = await _httpClient.GetAsync("gateway/donors");
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            // Public fallback to eligible donor listing when unauthenticated
            return await FindEligibleDonorsAsync(null, null);
        }

        response.EnsureSuccessStatusCode();
        var items = await response.Content.ReadFromJsonAsync<List<DonorDto>>() ?? new List<DonorDto>();
        return items.Select(MapDonor).ToList();
    }

    public async Task<Donor?> GetDonorByIdAsync(int donorId)
    {
        var dto = await _httpClient.GetFromJsonAsync<DonorDto>($"gateway/donors/{donorId}");
        return dto is null ? null : MapDonor(dto);
    }

    public async Task<bool> IsEmailAvailableAsync(string email, int? excludeDonorId = null) =>
        await _httpClient.GetFromJsonAsync<bool>($"gateway/donors/check-email?email={Uri.EscapeDataString(email)}");

    public async Task<Donor> RegisterDonorAsync(Donor donor, string? password = null)
    {
        var payload = new RegisterDonorDto
        {
            FullName = donor.FullName,
            Email = donor.Email,
            Phone = donor.Phone,
            DateOfBirth = donor.DateOfBirth,
            LastDonationDate = donor.LastDonationDate,
            City = donor.City,
            IsEligible = donor.IsEligible,
            BloodGroupId = donor.BloodGroupId,
            Password = password
        };

        var response = await _httpClient.PostAsJsonAsync("gateway/donors", payload);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new DuplicateEntityException($"A donor with email '{donor.Email}' already exists.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new DonorIneligibleException(await response.Content.ReadAsStringAsync());
        }

        var created = await response.Content.ReadFromJsonAsync<DonorDto>() ?? new DonorDto();
        donor.DonorId = created.DonorId;
        return donor;
    }

    public async Task<IReadOnlyList<Donor>> FindEligibleDonorsAsync(string? city, int? bloodGroupId)
    {
        var query = $"gateway/donors/eligible?city={Uri.EscapeDataString(city ?? string.Empty)}&bloodGroupId={bloodGroupId}";
        var items = await _httpClient.GetFromJsonAsync<List<DonorDto>>(query) ?? new List<DonorDto>();
        return items.Select(MapDonor).ToList();
    }

    public bool IsDonorCurrentlyEligible(Donor donor, DateTime? asOfDate = null) =>
        donor.IsEligible && donor.CalculateAge(asOfDate) is >= Donor.MinimumAge and <= Donor.MaximumAge && donor.MeetsCooldownRule(asOfDate);

    internal static Donor MapDonor(DonorDto d) => new()
    {
        DonorId = d.DonorId,
        FullName = d.FullName,
        Email = d.Email,
        Phone = d.Phone,
        DateOfBirth = d.DateOfBirth,
        LastDonationDate = d.LastDonationDate,
        City = d.City,
        IsEligible = d.IsEligible,
        BloodGroupId = d.BloodGroupId,
        BloodGroup = new BloodGroup { BloodGroupId = d.BloodGroupId, GroupCode = d.BloodGroupCode }
    };
}

public class GatewayInventoryService : IInventoryService
{
    private readonly HttpClient _httpClient;

    public GatewayInventoryService(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<IReadOnlyList<BloodUnit>> GetAllUnitsAsync()
    {
        var items = await _httpClient.GetFromJsonAsync<List<BloodUnitDto>>("gateway/inventory/units") ?? new List<BloodUnitDto>();
        return items.Select(u => new BloodUnit
        {
            BloodUnitId = u.BloodUnitId,
            UnitCode = u.UnitCode,
            BloodGroupId = u.BloodGroupId,
            BloodGroup = new BloodGroup { BloodGroupId = u.BloodGroupId, GroupCode = u.BloodGroupCode },
            DonorId = u.DonorId,
            DonationCampId = u.DonationCampId,
            AllocatedRequestId = u.AllocatedRequestId,
            VolumeMl = u.VolumeMl,
            CollectionDate = u.CollectionDate,
            ExpiryDate = u.ExpiryDate,
            Status = (EntityEnums.BloodUnitStatus)(int)u.Status
        }).ToList();
    }

    public async Task<IReadOnlyList<BloodGroupStockSummary>> GetStockSummaryAsync()
    {
        var items = await _httpClient.GetFromJsonAsync<List<BloodGroupStockSummaryDto>>("gateway/inventory/summary")
            ?? new List<BloodGroupStockSummaryDto>();

        return items.Select(s => new BloodGroupStockSummary
        {
            BloodGroupId = s.BloodGroupId,
            GroupCode = s.GroupCode,
            Description = s.Description,
            TotalUnits = s.TotalUnits,
            AvailableUnits = s.AvailableUnits,
            AllocatedUnits = s.AllocatedUnits,
            ExpiringSoonUnits = s.ExpiringSoonUnits,
            ExpiredUnits = s.ExpiredUnits
        }).ToList();
    }

    public async Task<BloodGroupStockSummary?> GetStockSummaryByCodeAsync(string groupCode)
    {
        var all = await GetStockSummaryAsync();
        return all.FirstOrDefault(s => s.GroupCode.Equals(groupCode.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public async Task<BloodUnit> AddBloodUnitAsync(BloodUnit unit)
    {
        var payload = new CreateBloodUnitDto
        {
            UnitCode = unit.UnitCode,
            BloodGroupId = unit.BloodGroupId,
            DonorId = unit.DonorId,
            DonationCampId = unit.DonationCampId,
            VolumeMl = unit.VolumeMl,
            CollectionDate = unit.CollectionDate,
            ExpiryDate = unit.ExpiryDate
        };

        var response = await _httpClient.PostAsJsonAsync("gateway/inventory/units", payload);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new DuplicateEntityException($"Blood unit code '{unit.UnitCode}' already exists.");
        }
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<BloodUnitDto>();
        if (created is not null) unit.BloodUnitId = created.BloodUnitId;
        return unit;
    }

    public async Task<int> FlagExpiredUnitsAsync(DateTime? asOfDate = null)
    {
        var response = await _httpClient.PostAsync("gateway/inventory/flag-expiring?days=7", null);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ExpiryCheckResponseDto>();
        return result?.ExpiredUnitsFlagged ?? 0;
    }

    public async Task<int> GetAvailableCountForGroupAsync(int bloodGroupId)
    {
        var summary = await GetStockSummaryAsync();
        return summary.FirstOrDefault(s => s.BloodGroupId == bloodGroupId)?.AvailableUnits ?? 0;
    }
}

public class GatewayRequestService : IRequestService
{
    private readonly HttpClient _httpClient;

    public event EventHandler<UrgentRequestEventArgs>? UrgentRequestRaised;

    public GatewayRequestService(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<IReadOnlyList<BloodRequest>> GetAllRequestsAsync()
    {
        var items = await _httpClient.GetFromJsonAsync<List<BloodRequestDto>>("gateway/requests") ?? new List<BloodRequestDto>();
        return items.Select(r => new BloodRequest
        {
            RequestId = r.RequestId,
            HospitalId = r.HospitalId,
            Hospital = new Hospital { HospitalId = r.HospitalId, Name = r.HospitalName, City = r.HospitalCity },
            BloodGroupId = r.BloodGroupId,
            BloodGroup = new BloodGroup { BloodGroupId = r.BloodGroupId, GroupCode = r.BloodGroupCode },
            UnitsRequired = r.UnitsRequired,
            UnitsFulfilled = r.UnitsFulfilled,
            UrgencyLevel = (EntityEnums.RequestUrgency)(int)r.UrgencyLevel,
            Status = (EntityEnums.RequestStatus)(int)r.Status,
            RequiredByDate = r.RequiredByDate,
            Notes = r.Notes,
            CreatedAt = r.CreatedAt
        }).ToList();
    }

    public async Task<BloodRequest?> GetRequestByIdAsync(int requestId)
    {
        var r = await _httpClient.GetFromJsonAsync<BloodRequestDto>($"gateway/requests/{requestId}");
        if (r is null) return null;
        return new BloodRequest
        {
            RequestId = r.RequestId,
            HospitalId = r.HospitalId,
            BloodGroupId = r.BloodGroupId,
            UnitsRequired = r.UnitsRequired,
            UnitsFulfilled = r.UnitsFulfilled,
            UrgencyLevel = (EntityEnums.RequestUrgency)(int)r.UrgencyLevel,
            Status = (EntityEnums.RequestStatus)(int)r.Status,
            RequiredByDate = r.RequiredByDate,
            Notes = r.Notes,
            CreatedAt = r.CreatedAt
        };
    }

    public async Task<BloodRequest> CreateRequestAsync(BloodRequest request)
    {
        var payload = new CreateBloodRequestDto
        {
            HospitalId = request.HospitalId,
            BloodGroupId = request.BloodGroupId,
            UnitsRequired = request.UnitsRequired,
            UrgencyLevel = (ContractEnums.RequestUrgency)(int)request.UrgencyLevel,
            RequiredByDate = request.RequiredByDate,
            Notes = request.Notes
        };

        var response = await _httpClient.PostAsJsonAsync("gateway/requests", payload);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<BloodRequestDto>();
        if (created is not null)
        {
            request.RequestId = created.RequestId;
            if (request.UrgencyLevel is EntityEnums.RequestUrgency.Urgent or EntityEnums.RequestUrgency.Critical)
            {
                UrgentRequestRaised?.Invoke(this, new UrgentRequestEventArgs(request));
            }
        }
        return request;
    }

    public async Task<int> FulfillRequestAsync(int requestId)
    {
        var response = await _httpClient.PostAsync($"gateway/requests/{requestId}/fulfill", null);
        if (!response.IsSuccessStatusCode)
        {
            throw new InsufficientStockException(await response.Content.ReadAsStringAsync());
        }

        var updated = await response.Content.ReadFromJsonAsync<BloodRequestDto>();
        return updated?.UnitsFulfilled ?? 0;
    }
}

public class GatewayCampService : ICampService
{
    private readonly HttpClient _httpClient;

    public GatewayCampService(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<IReadOnlyList<DonationCamp>> GetCampsAsync(int? year = null)
    {
        var url = year.HasValue ? $"gateway/camps?year={year}" : "gateway/camps";
        var items = await _httpClient.GetFromJsonAsync<List<DonationCampDto>>(url) ?? new List<DonationCampDto>();
        return items.Select(c => new DonationCamp
        {
            CampId = c.CampId,
            Title = c.Title,
            City = c.City,
            Venue = c.Venue,
            CampDate = c.CampDate,
            TargetUnits = c.TargetUnits,
            Status = (EntityEnums.CampStatus)(int)c.Status,
            Registrations = Enumerable.Range(0, c.RegisteredDonorsCount).Select(_ => new CampRegistration()).ToList()
        }).ToList();
    }

    public async Task<DonationCamp?> GetCampByIdAsync(int campId)
    {
        var c = await _httpClient.GetFromJsonAsync<DonationCampDto>($"gateway/camps/{campId}");
        if (c is null) return null;

        return new DonationCamp
        {
            CampId = c.CampId,
            Title = c.Title,
            City = c.City,
            Venue = c.Venue,
            CampDate = c.CampDate,
            TargetUnits = c.TargetUnits,
            Status = (EntityEnums.CampStatus)(int)c.Status,
            Registrations = c.Registrations.Select(r => new CampRegistration
            {
                CampRegistrationId = r.CampRegistrationId,
                DonorId = r.DonorId,
                CampId = c.CampId,
                RegisteredAt = r.RegisteredAt,
                AttendanceStatus = (EntityEnums.AttendanceStatus)(int)r.AttendanceStatus,
                Donor = new Donor
                {
                    DonorId = r.DonorId,
                    FullName = r.DonorName,
                    City = r.DonorCity,
                    BloodGroup = new BloodGroup { GroupCode = r.BloodGroupCode }
                }
            }).ToList()
        };
    }

    public async Task<DonationCamp> CreateCampAsync(DonationCamp camp)
    {
        var payload = new CreateCampDto
        {
            Title = camp.Title,
            City = camp.City,
            Venue = camp.Venue,
            CampDate = camp.CampDate,
            TargetUnits = camp.TargetUnits
        };
        var response = await _httpClient.PostAsJsonAsync("gateway/camps", payload);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<DonationCampDto>();
        if (created is not null) camp.CampId = created.CampId;
        return camp;
    }

    public async Task<CampRegistration> RegisterDonorForCampAsync(int campId, int donorId)
    {
        var response = await _httpClient.PostAsJsonAsync($"gateway/camps/{campId}/register", new RegisterForCampDto { DonorId = donorId });
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new DuplicateEntityException("Donor is already registered for this camp.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new DonorIneligibleException(await response.Content.ReadAsStringAsync());
        }

        return new CampRegistration { CampId = campId, DonorId = donorId };
    }
}

public class GatewayBloodGroupRepository : IRepository<BloodGroup>
{
    private readonly HttpClient _httpClient;

    public GatewayBloodGroupRepository(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<IReadOnlyList<BloodGroup>> GetAllAsync()
    {
        var groups = await _httpClient.GetFromJsonAsync<List<BloodGroupDto>>("gateway/inventory/bloodgroups")
            ?? new List<BloodGroupDto>();
        return groups.Select(g => new BloodGroup
        {
            BloodGroupId = g.BloodGroupId,
            GroupCode = g.GroupCode,
            Description = g.Description
        }).ToList();
    }

    public Task<BloodGroup?> GetByIdAsync(int id) => throw new NotSupportedException();
    public Task<IReadOnlyList<BloodGroup>> FindAsync(Expression<Func<BloodGroup, bool>> predicate) => throw new NotSupportedException();
    public Task<bool> AnyAsync(Expression<Func<BloodGroup, bool>> predicate) => throw new NotSupportedException();
    public Task AddAsync(BloodGroup entity) => throw new NotSupportedException();
    public void Update(BloodGroup entity) => throw new NotSupportedException();
    public void Remove(BloodGroup entity) => throw new NotSupportedException();
    public Task<int> SaveChangesAsync() => throw new NotSupportedException();
}

public class GatewayHospitalRepository : IRepository<Hospital>
{
    private readonly HttpClient _httpClient;

    public GatewayHospitalRepository(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<IReadOnlyList<Hospital>> GetAllAsync()
    {
        var hospitals = await _httpClient.GetFromJsonAsync<List<HospitalDto>>("gateway/requests/hospitals")
            ?? new List<HospitalDto>();
        return hospitals.Select(h => new Hospital
        {
            HospitalId = h.HospitalId,
            Name = h.Name,
            LicenseNumber = h.LicenseNumber,
            City = h.City,
            Address = h.Address,
            ContactPhone = h.ContactPhone
        }).ToList();
    }

    public Task<Hospital?> GetByIdAsync(int id) => throw new NotSupportedException();
    public Task<IReadOnlyList<Hospital>> FindAsync(Expression<Func<Hospital, bool>> predicate) => throw new NotSupportedException();
    public Task<bool> AnyAsync(Expression<Func<Hospital, bool>> predicate) => throw new NotSupportedException();
    public Task AddAsync(Hospital entity) => throw new NotSupportedException();
    public void Update(Hospital entity) => throw new NotSupportedException();
    public void Remove(Hospital entity) => throw new NotSupportedException();
    public Task<int> SaveChangesAsync() => throw new NotSupportedException();
}
