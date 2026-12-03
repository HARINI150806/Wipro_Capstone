using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using Moq;
using InventorySvc = BloodBankConnect.Web.Services.Implementations.InventoryService;

namespace BloodBankConnect.Tests;

public class InventoryServiceTests
{
    private readonly Mock<IBloodUnitRepository> _unitRepoMock = new();
    private readonly Mock<IRepository<BloodGroup>> _groupRepoMock = new();
    private readonly InventorySvc _service;

    public InventoryServiceTests()
    {
        _service = new InventorySvc(_unitRepoMock.Object, _groupRepoMock.Object);
    }

    [Fact]
    public async Task AddBloodUnitAsync_ValidUnit_NormalizesUnitCodeAndSaves()
    {
        _unitRepoMock.Setup(r => r.GetByUnitCodeAsync("bu-101")).ReturnsAsync((BloodUnit?)null);

        var unit = new BloodUnit
        {
            UnitCode = "bu-101",
            BloodGroupId = 1,
            DonorId = 1,
            VolumeMl = 450,
            CollectionDate = DateTime.Today,
            ExpiryDate = DateTime.Today.AddDays(35)
        };

        var result = await _service.AddBloodUnitAsync(unit);

        Assert.Equal("BU-101", result.UnitCode);
        _unitRepoMock.Verify(r => r.AddAsync(unit), Times.Once);
        _unitRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task AddBloodUnitAsync_DuplicateUnitCode_ThrowsDuplicateEntityException()
    {
        _unitRepoMock.Setup(r => r.GetByUnitCodeAsync("BU-101"))
            .ReturnsAsync(new BloodUnit { BloodUnitId = 1, UnitCode = "BU-101" });

        var unit = new BloodUnit
        {
            UnitCode = "BU-101",
            BloodGroupId = 1,
            DonorId = 1,
            CollectionDate = DateTime.Today,
            ExpiryDate = DateTime.Today.AddDays(30)
        };

        await Assert.ThrowsAsync<DuplicateEntityException>(() => _service.AddBloodUnitAsync(unit));
    }

    [Fact]
    public async Task FlagExpiredUnitsAsync_MarksOnlyPastDueAvailableUnitsAsExpired()
    {
        var units = new List<BloodUnit>
        {
            new() { BloodUnitId = 1, Status = BloodUnitStatus.Available, ExpiryDate = DateTime.Today.AddDays(-2) },
            new() { BloodUnitId = 2, Status = BloodUnitStatus.Available, ExpiryDate = DateTime.Today.AddDays(10) },
            new() { BloodUnitId = 3, Status = BloodUnitStatus.Allocated, ExpiryDate = DateTime.Today.AddDays(-5) }
        };

        _unitRepoMock.Setup(r => r.GetAllAsync()).ReturnsAsync(units);

        var flagged = await _service.FlagExpiredUnitsAsync(DateTime.Today);

        Assert.Equal(1, flagged);
        Assert.Equal(BloodUnitStatus.Expired, units[0].Status);
        Assert.Equal(BloodUnitStatus.Available, units[1].Status);
        _unitRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}
