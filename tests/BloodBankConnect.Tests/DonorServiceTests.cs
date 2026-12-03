using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using Moq;
using DonorSvc = BloodBankConnect.Web.Services.Implementations.DonorService;

namespace BloodBankConnect.Tests;

public class DonorServiceTests
{
    private readonly Mock<IDonorRepository> _donorRepoMock = new();
    private readonly DonorSvc _service;

    public DonorServiceTests()
    {
        _service = new DonorSvc(_donorRepoMock.Object);
    }

    [Fact]
    public async Task RegisterDonorAsync_ValidAdultDonor_SavesAndReturnsDonor()
    {
        _donorRepoMock.Setup(r => r.GetByEmailAsync("jane@example.com")).ReturnsAsync((Donor?)null);

        var donor = new Donor
        {
            FullName = "Jane Doe",
            Email = "jane@example.com",
            Phone = "9876543210",
            DateOfBirth = DateTime.Today.AddYears(-26),
            LastDonationDate = DateTime.Today.AddDays(-120),
            City = "Chennai",
            BloodGroupId = 1,
            IsEligible = true
        };

        var result = await _service.RegisterDonorAsync(donor);

        Assert.True(result.IsEligible);
        _donorRepoMock.Verify(r => r.AddAsync(It.IsAny<Donor>()), Times.Once);
        _donorRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task RegisterDonorAsync_UnderageDonor_ThrowsDonorIneligibleException()
    {
        var donor = new Donor
        {
            FullName = "Young Donor",
            Email = "young@example.com",
            Phone = "9876543210",
            DateOfBirth = DateTime.Today.AddYears(-16),
            City = "Chennai",
            BloodGroupId = 1
        };

        await Assert.ThrowsAsync<DonorIneligibleException>(() => _service.RegisterDonorAsync(donor));
    }

    [Fact]
    public async Task RegisterDonorAsync_RecentDonationWithinCooldown_SetsIsEligibleFalse()
    {
        _donorRepoMock.Setup(r => r.GetByEmailAsync("recent@example.com")).ReturnsAsync((Donor?)null);

        var donor = new Donor
        {
            FullName = "Recent Donor",
            Email = "recent@example.com",
            Phone = "9876543210",
            DateOfBirth = DateTime.Today.AddYears(-30),
            LastDonationDate = DateTime.Today.AddDays(-20),
            City = "Bengaluru",
            BloodGroupId = 3,
            IsEligible = true
        };

        var result = await _service.RegisterDonorAsync(donor);

        Assert.False(result.IsEligible);
    }

    [Fact]
    public async Task RegisterDonorAsync_DuplicateEmail_ThrowsDuplicateEntityException()
    {
        _donorRepoMock.Setup(r => r.GetByEmailAsync("dup@example.com"))
            .ReturnsAsync(new Donor { DonorId = 10, Email = "dup@example.com" });

        var donor = new Donor
        {
            FullName = "Dup Donor",
            Email = "dup@example.com",
            Phone = "9876543210",
            DateOfBirth = DateTime.Today.AddYears(-24),
            City = "Chennai",
            BloodGroupId = 1
        };

        await Assert.ThrowsAsync<DuplicateEntityException>(() => _service.RegisterDonorAsync(donor));
    }

    [Fact]
    public void Donor_IValidatableObject_RejectsEligibleDonorDuringCooldown()
    {
        var donor = new Donor
        {
            FullName = "Cooldown Check",
            Email = "cooldown@example.com",
            Phone = "9876543210",
            DateOfBirth = DateTime.Today.AddYears(-28),
            LastDonationDate = DateTime.Today.AddDays(-15),
            City = "Chennai",
            BloodGroupId = 1,
            IsEligible = true
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(donor, new ValidationContext(donor), results, validateAllProperties: true);

        Assert.False(isValid);
        Assert.Contains(results, r => r.ErrorMessage!.Contains("90 days", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task FindEligibleDonorsAsync_FiltersOutIneligibleAndCooldownDonors()
    {
        var candidates = new List<Donor>
        {
            new()
            {
                DonorId = 1, FullName = "Eligible One", City = "Chennai", BloodGroupId = 8,
                DateOfBirth = DateTime.Today.AddYears(-27), LastDonationDate = DateTime.Today.AddDays(-100), IsEligible = true
            },
            new()
            {
                DonorId = 2, FullName = "Cooldown Donor", City = "Chennai", BloodGroupId = 8,
                DateOfBirth = DateTime.Today.AddYears(-27), LastDonationDate = DateTime.Today.AddDays(-10), IsEligible = true
            },
            new()
            {
                DonorId = 3, FullName = "Disabled Donor", City = "Chennai", BloodGroupId = 8,
                DateOfBirth = DateTime.Today.AddYears(-27), LastDonationDate = null, IsEligible = false
            }
        };

        _donorRepoMock.Setup(r => r.FindByCityAndBloodGroupAsync("Chennai", 8)).ReturnsAsync(candidates);

        var eligible = await _service.FindEligibleDonorsAsync("Chennai", 8);

        Assert.Single(eligible);
        Assert.Equal("Eligible One", eligible[0].FullName);
    }
}
