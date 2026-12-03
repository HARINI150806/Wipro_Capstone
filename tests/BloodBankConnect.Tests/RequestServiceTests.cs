using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RequestSvc = BloodBankConnect.Web.Services.Implementations.RequestService;

namespace BloodBankConnect.Tests;

public class RequestServiceTests
{
    private readonly Mock<IRequestRepository> _requestRepoMock = new();
    private readonly Mock<IBloodUnitRepository> _unitRepoMock = new();
    private readonly RequestSvc _service;

    public RequestServiceTests()
    {
        _requestRepoMock.Setup(r => r.IsSqlServerRelational()).Returns(false);
        _service = new RequestSvc(
            _requestRepoMock.Object,
            _unitRepoMock.Object,
            NullLogger<RequestSvc>.Instance);
    }

    [Fact]
    public async Task CreateRequestAsync_UrgentRequest_RaisesUrgentRequestRaisedEvent()
    {
        var eventTriggered = false;
        _service.UrgentRequestRaised += (_, args) =>
        {
            eventTriggered = args.Request.UrgencyLevel == RequestUrgency.Urgent;
        };

        var req = new BloodRequest
        {
            HospitalId = 1,
            BloodGroupId = 8,
            UnitsRequired = 3,
            UrgencyLevel = RequestUrgency.Urgent,
            RequiredByDate = DateTime.Today.AddDays(1)
        };

        var created = await _service.CreateRequestAsync(req);

        Assert.True(eventTriggered);
        Assert.Equal(RequestStatus.Pending, created.Status);
        _requestRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task FulfillRequestAsync_SufficientStock_AllocatesUnitsFefoAndMarksFulfilled()
    {
        var req = new BloodRequest
        {
            RequestId = 10,
            BloodGroupId = 8,
            UnitsRequired = 2,
            UnitsFulfilled = 0,
            Status = RequestStatus.Pending
        };

        var units = new List<BloodUnit>
        {
            new() { BloodUnitId = 101, BloodGroupId = 8, Status = BloodUnitStatus.Available, ExpiryDate = DateTime.Today.AddDays(3) },
            new() { BloodUnitId = 102, BloodGroupId = 8, Status = BloodUnitStatus.Available, ExpiryDate = DateTime.Today.AddDays(8) },
            new() { BloodUnitId = 103, BloodGroupId = 8, Status = BloodUnitStatus.Available, ExpiryDate = DateTime.Today.AddDays(20) }
        };

        _requestRepoMock.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(req);
        _unitRepoMock.Setup(r => r.GetAvailableUnitsFefoAsync(8, It.IsAny<DateTime>())).ReturnsAsync(units);

        var allocated = await _service.FulfillRequestAsync(10);

        Assert.Equal(2, allocated);
        Assert.Equal(RequestStatus.Fulfilled, req.Status);
        Assert.Equal(2, req.UnitsFulfilled);
        Assert.Equal(BloodUnitStatus.Allocated, units[0].Status);
        Assert.Equal(BloodUnitStatus.Allocated, units[1].Status);
        Assert.Equal(BloodUnitStatus.Available, units[2].Status);
    }

    [Fact]
    public async Task FulfillRequestAsync_PartialStock_MarksPartiallyFulfilled()
    {
        var req = new BloodRequest
        {
            RequestId = 11,
            BloodGroupId = 1,
            UnitsRequired = 3,
            UnitsFulfilled = 0,
            Status = RequestStatus.Pending
        };

        var units = new List<BloodUnit>
        {
            new() { BloodUnitId = 201, BloodGroupId = 1, Status = BloodUnitStatus.Available, ExpiryDate = DateTime.Today.AddDays(4) }
        };

        _requestRepoMock.Setup(r => r.GetByIdWithDetailsAsync(11)).ReturnsAsync(req);
        _unitRepoMock.Setup(r => r.GetAvailableUnitsFefoAsync(1, It.IsAny<DateTime>())).ReturnsAsync(units);

        var allocated = await _service.FulfillRequestAsync(11);

        Assert.Equal(1, allocated);
        Assert.Equal(RequestStatus.PartiallyFulfilled, req.Status);
        Assert.Equal(1, req.UnitsFulfilled);
    }

    [Fact]
    public async Task FulfillRequestAsync_NoAvailableStock_ThrowsInsufficientStockException()
    {
        var req = new BloodRequest
        {
            RequestId = 12,
            BloodGroupId = 4,
            UnitsRequired = 2,
            UnitsFulfilled = 0,
            Status = RequestStatus.Pending
        };

        _requestRepoMock.Setup(r => r.GetByIdWithDetailsAsync(12)).ReturnsAsync(req);
        _unitRepoMock.Setup(r => r.GetAvailableUnitsFefoAsync(4, It.IsAny<DateTime>())).ReturnsAsync(Array.Empty<BloodUnit>());

        await Assert.ThrowsAsync<InsufficientStockException>(() => _service.FulfillRequestAsync(12));
    }

    [Fact]
    public async Task FulfillRequestAsync_MissingRequest_ThrowsEntityNotFoundException()
    {
        _requestRepoMock.Setup(r => r.GetByIdWithDetailsAsync(999)).ReturnsAsync((BloodRequest?)null);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _service.FulfillRequestAsync(999));
    }
}
