using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;

namespace BloodBankConnect.Web.Services.Implementations;

public class DonorService : IDonorService
{
    private readonly IDonorRepository _donorRepository;

    // Delegate predicate encapsulating domain eligibility logic
    private readonly Func<Donor, DateTime, bool> _eligibilityRule = (donor, asOf) =>
    {
        var age = donor.CalculateAge(asOf);
        return donor.IsEligible
               && age >= Donor.MinimumAge
               && age <= Donor.MaximumAge
               && donor.MeetsCooldownRule(asOf);
    };

    public DonorService(IDonorRepository donorRepository)
    {
        _donorRepository = donorRepository;
    }

    public Task<IReadOnlyList<Donor>> GetAllDonorsAsync() =>
        _donorRepository.GetAllWithBloodGroupAsync();

    public Task<Donor?> GetDonorByIdAsync(int donorId) =>
        _donorRepository.GetByIdWithDetailsAsync(donorId);

    public async Task<bool> IsEmailAvailableAsync(string email, int? excludeDonorId = null)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var existing = await _donorRepository.GetByEmailAsync(email.Trim());
        return existing is null || (excludeDonorId.HasValue && existing.DonorId == excludeDonorId.Value);
    }

    public async Task<Donor> RegisterDonorAsync(Donor donor)
    {
        var age = donor.CalculateAge(DateTime.Today);
        if (age < Donor.MinimumAge || age > Donor.MaximumAge)
        {
            throw new DonorIneligibleException($"Donor age must be between {Donor.MinimumAge} and {Donor.MaximumAge} years.");
        }

        if (donor.LastDonationDate.HasValue && donor.LastDonationDate.Value.Date > DateTime.Today)
        {
            throw new DonorIneligibleException("Last donation date cannot be in the future.");
        }

        if (!await IsEmailAvailableAsync(donor.Email))
        {
            throw new DuplicateEntityException($"A donor with email '{donor.Email}' already exists.");
        }

        // Automatically enforce 90-day cooldown if donor donated recently
        if (!donor.MeetsCooldownRule(DateTime.Today))
        {
            donor.IsEligible = false;
        }

        donor.Email = donor.Email.Trim();
        donor.City = donor.City.Trim();

        await _donorRepository.AddAsync(donor);
        await _donorRepository.SaveChangesAsync();
        return donor;
    }

    public async Task<IReadOnlyList<Donor>> FindEligibleDonorsAsync(string? city, int? bloodGroupId)
    {
        var candidates = await _donorRepository.FindByCityAndBloodGroupAsync(city, bloodGroupId);
        var today = DateTime.Today;

        return candidates
            .Where(d => _eligibilityRule(d, today))
            .OrderBy(d => d.LastDonationDate ?? DateTime.MinValue)
            .ToList();
    }

    public bool IsDonorCurrentlyEligible(Donor donor, DateTime? asOfDate = null) =>
        _eligibilityRule(donor, asOfDate ?? DateTime.Today);
}
