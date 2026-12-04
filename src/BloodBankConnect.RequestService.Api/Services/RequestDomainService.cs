using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Enums;
using BloodBankConnect.Contracts.Events;
using BloodBankConnect.RequestService.Api.Data;
using BloodBankConnect.RequestService.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.RequestService.Api.Services;

public interface IServiceBusEventPublisher
{
    Task PublishUrgentRequestAsync(UrgentRequestIntegrationEvent evt);
}

public class AzureServiceBusPublisher : IServiceBusEventPublisher
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<AzureServiceBusPublisher> _logger;

    public AzureServiceBusPublisher(IConfiguration configuration, ILogger<AzureServiceBusPublisher> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task PublishUrgentRequestAsync(UrgentRequestIntegrationEvent evt)
    {
        var connectionString = _configuration["ServiceBus:ConnectionString"];
        var queueName = _configuration["ServiceBus:UrgentRequestQueue"] ?? "urgent-requests";

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            _logger.LogWarning(
                "ServiceBus:ConnectionString not configured. Simulated UrgentRequest event for Request #{RequestId} ({Group}, {City}).",
                evt.RequestId,
                evt.BloodGroupCode,
                evt.City);
            return;
        }

        await using var client = new ServiceBusClient(connectionString);
        await using var sender = client.CreateSender(queueName);
        var message = new ServiceBusMessage(JsonSerializer.Serialize(evt))
        {
            ContentType = "application/json",
            Subject = "UrgentRequest",
            MessageId = $"urgent-req-{evt.RequestId}"
        };

        await sender.SendMessageAsync(message);
        _logger.LogInformation("Published UrgentRequest #{RequestId} to Azure Service Bus queue '{Queue}'.", evt.RequestId, queueName);
    }
}

public interface IInventoryAllocationClient
{
    Task<AllocateUnitsResponseDto> AllocateFefoAsync(AllocateUnitsRequestDto dto, string? bearerToken);
}

public class InventoryAllocationClient : IInventoryAllocationClient
{
    private readonly HttpClient _httpClient;

    public InventoryAllocationClient(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<AllocateUnitsResponseDto> AllocateFefoAsync(AllocateUnitsRequestDto dto, string? bearerToken)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "api/inventory/allocate")
        {
            Content = JsonContent.Create(dto)
        };
        if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        var response = await _httpClient.SendAsync(req);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AllocateUnitsResponseDto>() ?? new AllocateUnitsResponseDto();
    }
}

public interface IDonorAccountClient
{
    Task RegisterHospitalAccountAsync(RegisterHospitalAccountDto dto);
}

public class DonorAccountClient : IDonorAccountClient
{
    private readonly HttpClient _httpClient;

    public DonorAccountClient(HttpClient httpClient) => _httpClient = httpClient;

    public async Task RegisterHospitalAccountAsync(RegisterHospitalAccountDto dto)
    {
        var response = await _httpClient.PostAsJsonAsync("api/auth/register-hospital", dto);
        if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
        {
            throw new InvalidOperationException($"An account with email '{dto.Email}' already exists.");
        }
        response.EnsureSuccessStatusCode();
    }
}

public interface IRequestDomainService
{
    Task<IReadOnlyList<HospitalDto>> GetHospitalsAsync();
    Task<HospitalDto> RegisterHospitalAsync(RegisterHospitalDto dto);
    Task<IReadOnlyList<BloodRequestDto>> GetAllAsync();
    Task<BloodRequestDto?> GetByIdAsync(int id);
    Task<BloodRequestDto> CreateAsync(CreateBloodRequestDto dto);
    Task<BloodRequestDto> FulfillAsync(int requestId, string? bearerToken);
}

public class RequestDomainService : IRequestDomainService
{
    private readonly RequestDbContext _db;
    private readonly IServiceBusEventPublisher _publisher;
    private readonly IInventoryAllocationClient _inventoryClient;
    private readonly IDonorAccountClient? _donorAccountClient;

    public RequestDomainService(
        RequestDbContext db,
        IServiceBusEventPublisher publisher,
        IInventoryAllocationClient inventoryClient,
        IDonorAccountClient? donorAccountClient = null)
    {
        _db = db;
        _publisher = publisher;
        _inventoryClient = inventoryClient;
        _donorAccountClient = donorAccountClient;
    }

    public async Task<HospitalDto> RegisterHospitalAsync(RegisterHospitalDto dto)
    {
        var license = dto.LicenseNumber.Trim().ToUpperInvariant();
        if (await _db.Hospitals.AnyAsync(h => h.LicenseNumber.ToUpper() == license))
        {
            throw new InvalidOperationException($"A hospital with license number '{license}' already exists.");
        }

        var hospital = new HospitalEntity
        {
            Name = dto.Name.Trim(),
            LicenseNumber = license,
            City = dto.City.Trim(),
            Address = dto.Address.Trim(),
            ContactPhone = dto.ContactPhone.Trim()
        };

        _db.Hospitals.Add(hospital);
        await _db.SaveChangesAsync();

        try
        {
            if (_donorAccountClient is not null)
            {
                await _donorAccountClient.RegisterHospitalAccountAsync(new RegisterHospitalAccountDto
                {
                    Email = dto.Email.Trim(),
                    Password = dto.Password,
                    FullName = hospital.Name,
                    HospitalId = hospital.HospitalId
                });
            }
        }
        catch
        {
            // Roll back hospital creation if login account email conflicts or fails
            _db.Hospitals.Remove(hospital);
            await _db.SaveChangesAsync();
            throw;
        }

        return new HospitalDto
        {
            HospitalId = hospital.HospitalId,
            Name = hospital.Name,
            LicenseNumber = hospital.LicenseNumber,
            City = hospital.City,
            Address = hospital.Address,
            ContactPhone = hospital.ContactPhone
        };
    }

    public async Task<IReadOnlyList<HospitalDto>> GetHospitalsAsync() =>
        await _db.Hospitals.AsNoTracking()
            .OrderBy(h => h.Name)
            .Select(h => new HospitalDto
            {
                HospitalId = h.HospitalId,
                Name = h.Name,
                LicenseNumber = h.LicenseNumber,
                City = h.City,
                Address = h.Address,
                ContactPhone = h.ContactPhone
            })
            .ToListAsync();

    public async Task<IReadOnlyList<BloodRequestDto>> GetAllAsync()
    {
        var requests = await _db.Requests
            .Include(r => r.Hospital)
            .AsNoTracking()
            .OrderByDescending(r => r.UrgencyLevel)
            .ThenBy(r => r.RequiredByDate)
            .ToListAsync();

        return requests.Select(MapToDto).ToList();
    }

    public async Task<BloodRequestDto?> GetByIdAsync(int id)
    {
        var entity = await _db.Requests.Include(r => r.Hospital).AsNoTracking().FirstOrDefaultAsync(r => r.RequestId == id);
        return entity is null ? null : MapToDto(entity);
    }

    public async Task<BloodRequestDto> CreateAsync(CreateBloodRequestDto dto)
    {
        var hospital = await _db.Hospitals.FirstOrDefaultAsync(h => h.HospitalId == dto.HospitalId)
            ?? throw new KeyNotFoundException($"Hospital {dto.HospitalId} not found.");

        var entity = new BloodRequestEntity
        {
            HospitalId = dto.HospitalId,
            BloodGroupId = dto.BloodGroupId,
            BloodGroupCode = RequestDbSeeder.GetBloodGroupCode(dto.BloodGroupId),
            UnitsRequired = dto.UnitsRequired,
            UnitsFulfilled = 0,
            UrgencyLevel = dto.UrgencyLevel,
            Status = RequestStatus.Pending,
            RequiredByDate = dto.RequiredByDate.Date,
            Notes = dto.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _db.Requests.Add(entity);
        await _db.SaveChangesAsync();

        if (entity.UrgencyLevel is RequestUrgency.Urgent or RequestUrgency.Critical)
        {
            await _publisher.PublishUrgentRequestAsync(new UrgentRequestIntegrationEvent(
                entity.RequestId,
                hospital.HospitalId,
                hospital.Name,
                hospital.City,
                entity.BloodGroupId,
                entity.BloodGroupCode,
                entity.UnitsRequired,
                entity.UrgencyLevel,
                entity.RequiredByDate,
                DateTime.UtcNow));
        }

        entity.Hospital = hospital;
        return MapToDto(entity);
    }

    public async Task<BloodRequestDto> FulfillAsync(int requestId, string? bearerToken)
    {
        var entity = await _db.Requests.Include(r => r.Hospital).FirstOrDefaultAsync(r => r.RequestId == requestId)
            ?? throw new KeyNotFoundException($"Request #{requestId} not found.");

        if (entity.Status is RequestStatus.Fulfilled or RequestStatus.Cancelled)
        {
            throw new InvalidOperationException($"Request #{requestId} is already {entity.Status}.");
        }

        var allocation = await _inventoryClient.AllocateFefoAsync(new AllocateUnitsRequestDto
        {
            RequestId = entity.RequestId,
            BloodGroupId = entity.BloodGroupId,
            UnitsNeeded = entity.RemainingUnits
        }, bearerToken);

        if (allocation.AllocatedCount == 0)
        {
            throw new InvalidOperationException($"No available non-expired stock for blood group {entity.BloodGroupCode}.");
        }

        entity.UnitsFulfilled += allocation.AllocatedCount;
        entity.Status = entity.UnitsFulfilled >= entity.UnitsRequired
            ? RequestStatus.Fulfilled
            : RequestStatus.PartiallyFulfilled;

        await _db.SaveChangesAsync();
        return MapToDto(entity);
    }

    private static BloodRequestDto MapToDto(BloodRequestEntity r) => new()
    {
        RequestId = r.RequestId,
        HospitalId = r.HospitalId,
        HospitalName = r.Hospital?.Name ?? string.Empty,
        HospitalCity = r.Hospital?.City ?? string.Empty,
        BloodGroupId = r.BloodGroupId,
        BloodGroupCode = r.BloodGroupCode,
        UnitsRequired = r.UnitsRequired,
        UnitsFulfilled = r.UnitsFulfilled,
        UrgencyLevel = r.UrgencyLevel,
        Status = r.Status,
        RequiredByDate = r.RequiredByDate,
        Notes = r.Notes,
        CreatedAt = r.CreatedAt
    };
}
