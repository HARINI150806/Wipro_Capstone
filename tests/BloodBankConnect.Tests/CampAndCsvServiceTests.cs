using System.Text;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Models.Views;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Implementations;
using Moq;

namespace BloodBankConnect.Tests;

public class CampAndCsvServiceTests
{
    private readonly Mock<IDonationCampRepository> _campRepoMock = new();
    private readonly Mock<IDonorRepository> _donorRepoMock = new();
    private readonly CampService _campService;
    private readonly CsvService _csvService = new();

    public CampAndCsvServiceTests()
    {
        _campService = new CampService(_campRepoMock.Object, _donorRepoMock.Object);
    }

    [Fact]
    public async Task RegisterDonorForCampAsync_EligibleDonor_CreatesRegistration()
    {
        var camp = new DonationCamp { CampId = 1, Title = "City Camp", CampDate = DateTime.Today.AddDays(5), Status = CampStatus.Scheduled };
        var donor = new Donor { DonorId = 2, FullName = "Ravi", IsEligible = true, LastDonationDate = DateTime.Today.AddDays(-120) };

        _campRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(camp);
        _donorRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(donor);
        _campRepoMock.Setup(r => r.GetRegistrationAsync(2, 1)).ReturnsAsync((CampRegistration?)null);

        var registration = await _campService.RegisterDonorForCampAsync(1, 2);

        Assert.Equal(1, registration.CampId);
        Assert.Equal(2, registration.DonorId);
        _campRepoMock.Verify(r => r.AddRegistrationAsync(It.IsAny<CampRegistration>()), Times.Once);
    }

    [Fact]
    public async Task RegisterDonorForCampAsync_DuplicateRegistration_ThrowsDuplicateEntityException()
    {
        var camp = new DonationCamp { CampId = 1, Title = "City Camp", CampDate = DateTime.Today.AddDays(5), Status = CampStatus.Scheduled };
        var donor = new Donor { DonorId = 2, FullName = "Ravi", IsEligible = true };

        _campRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(camp);
        _donorRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(donor);
        _campRepoMock.Setup(r => r.GetRegistrationAsync(2, 1)).ReturnsAsync(new CampRegistration { CampId = 1, DonorId = 2 });

        await Assert.ThrowsAsync<DuplicateEntityException>(() => _campService.RegisterDonorForCampAsync(1, 2));
    }

    [Fact]
    public void ExportStockSummaryToCsv_ProducesValidCsvHeaderAndRows()
    {
        var data = new[]
        {
            new BloodGroupStockSummary
            {
                BloodGroupId = 8,
                GroupCode = "O-",
                Description = "O Negative",
                TotalUnits = 5,
                AvailableUnits = 3,
                AllocatedUnits = 2,
                ExpiringSoonUnits = 1,
                ExpiredUnits = 0
            }
        };

        var bytes = _csvService.ExportStockSummaryToCsv(data);
        var csvText = Encoding.UTF8.GetString(bytes);

        Assert.Contains("BloodGroupId,GroupCode,Description", csvText);
        Assert.Contains("\"O-\"", csvText);
    }

    [Fact]
    public async Task ParseBloodUnitsFromCsvAsync_ParsesValidRowsCorrectly()
    {
        var csvContent = "UnitCode,BloodGroupId,DonorId,VolumeMl,CollectionDate,ExpiryDate\n" +
                         "BU-CSV-001,1,2,450,2026-12-01,2027-01-05\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csvContent));

        var units = await _csvService.ParseBloodUnitsFromCsvAsync(stream);

        Assert.Single(units);
        Assert.Equal("BU-CSV-001", units[0].UnitCode);
        Assert.Equal(450, units[0].VolumeMl);
    }
}
