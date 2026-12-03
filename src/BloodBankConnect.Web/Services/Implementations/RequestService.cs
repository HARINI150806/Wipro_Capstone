using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;

namespace BloodBankConnect.Web.Services.Implementations;

public class RequestService : IRequestService
{
    private readonly IRequestRepository _requestRepository;
    private readonly IBloodUnitRepository _bloodUnitRepository;
    private readonly ILogger<RequestService> _logger;

    public event EventHandler<UrgentRequestEventArgs>? UrgentRequestRaised;

    public RequestService(
        IRequestRepository requestRepository,
        IBloodUnitRepository bloodUnitRepository,
        ILogger<RequestService> logger)
    {
        _requestRepository = requestRepository;
        _bloodUnitRepository = bloodUnitRepository;
        _logger = logger;
    }

    public Task<IReadOnlyList<BloodRequest>> GetAllRequestsAsync() =>
        _requestRepository.GetAllWithDetailsAsync();

    public Task<BloodRequest?> GetRequestByIdAsync(int requestId) =>
        _requestRepository.GetByIdWithDetailsAsync(requestId);

    public async Task<BloodRequest> CreateRequestAsync(BloodRequest request)
    {
        if (request.UnitsRequired < 1)
        {
            throw new ArgumentException("At least 1 unit must be requested.");
        }

        request.Status = RequestStatus.Pending;
        request.UnitsFulfilled = 0;
        request.CreatedAt = DateTime.UtcNow;

        await _requestRepository.AddAsync(request);
        await _requestRepository.SaveChangesAsync();

        if (request.UrgencyLevel is RequestUrgency.Urgent or RequestUrgency.Critical)
        {
            _logger.LogWarning(
                "Urgent blood request {RequestId} raised for BloodGroupId={BloodGroupId}, Units={Units}.",
                request.RequestId,
                request.BloodGroupId,
                request.UnitsRequired);

            UrgentRequestRaised?.Invoke(this, new UrgentRequestEventArgs(request));
        }

        return request;
    }

    public async Task<int> FulfillRequestAsync(int requestId)
    {
        var request = await _requestRepository.GetByIdWithDetailsAsync(requestId)
            ?? throw new EntityNotFoundException(nameof(BloodRequest), requestId);

        if (request.Status is RequestStatus.Fulfilled or RequestStatus.Cancelled)
        {
            throw new InvalidOperationException($"Request #{requestId} is already {request.Status} and cannot be fulfilled again.");
        }

        int allocatedCount;

        if (_requestRepository.IsSqlServerRelational())
        {
            allocatedCount = await _requestRepository.FulfillWithStoredProcedureAsync(requestId);
        }
        else
        {
            var availableUnits = await _bloodUnitRepository.GetAvailableUnitsFefoAsync(
                request.BloodGroupId,
                DateTime.Today);

            var unitsToAllocate = availableUnits.Take(request.RemainingUnits).ToList();
            foreach (var unit in unitsToAllocate)
            {
                unit.Status = BloodUnitStatus.Allocated;
                unit.AllocatedRequestId = request.RequestId;
                _bloodUnitRepository.Update(unit);
            }

            allocatedCount = unitsToAllocate.Count;

            if (allocatedCount > 0)
            {
                request.UnitsFulfilled += allocatedCount;
                request.Status = request.UnitsFulfilled >= request.UnitsRequired
                    ? RequestStatus.Fulfilled
                    : RequestStatus.PartiallyFulfilled;

                _requestRepository.Update(request);
                await _requestRepository.SaveChangesAsync();
            }
        }

        if (allocatedCount == 0)
        {
            throw new InsufficientStockException(
                $"No available non-expired blood units found for BloodGroupId {request.BloodGroupId}.");
        }

        return allocatedCount;
    }
}
