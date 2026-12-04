using System.Globalization;
using System.Text;
using BloodBankConnect.Web.Data;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Models.Views;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.Web.Services.Implementations;

public class CampService : ICampService
{
    private readonly IDonationCampRepository _campRepository;
    private readonly IDonorRepository _donorRepository;

    public CampService(IDonationCampRepository campRepository, IDonorRepository donorRepository)
    {
        _campRepository = campRepository;
        _donorRepository = donorRepository;
    }

    public Task<IReadOnlyList<DonationCamp>> GetCampsAsync(int? year = null) =>
        _campRepository.GetAllWithRegistrationsAsync(year);

    public Task<DonationCamp?> GetCampByIdAsync(int campId) =>
        _campRepository.GetByIdWithRegistrationsAsync(campId);

    public async Task<DonationCamp> CreateCampAsync(DonationCamp camp)
    {
        camp.Title = camp.Title.Trim();
        camp.City = camp.City.Trim();
        camp.Venue = camp.Venue.Trim();

        await _campRepository.AddAsync(camp);
        await _campRepository.SaveChangesAsync();
        return camp;
    }

    public async Task<CampRegistration> RegisterDonorForCampAsync(int campId, int donorId)
    {
        var camp = await _campRepository.GetByIdAsync(campId)
            ?? throw new EntityNotFoundException(nameof(DonationCamp), campId);

        if (camp.Status is CampStatus.Completed or CampStatus.Cancelled)
        {
            throw new InvalidOperationException($"Cannot register for camp '{camp.Title}' because it is {camp.Status}.");
        }

        var donor = await _donorRepository.GetByIdAsync(donorId)
            ?? throw new EntityNotFoundException(nameof(Donor), donorId);

        if (!donor.IsEligible || !donor.MeetsCooldownRule(camp.CampDate))
        {
            throw new DonorIneligibleException($"Donor '{donor.FullName}' is not eligible to register for this camp.");
        }

        var existing = await _campRepository.GetRegistrationAsync(donorId, campId);
        if (existing is not null)
        {
            throw new DuplicateEntityException($"Donor '{donor.FullName}' is already registered for '{camp.Title}'.");
        }

        var registration = new CampRegistration
        {
            CampId = campId,
            DonorId = donorId,
            RegisteredAt = DateTime.UtcNow,
            AttendanceStatus = AttendanceStatus.Registered
        };

        await _campRepository.AddRegistrationAsync(registration);
        await _campRepository.SaveChangesAsync();
        return registration;
    }
}

public class CsvService : ICsvService
{
    public byte[] ExportStockSummaryToCsv(IEnumerable<BloodGroupStockSummary> summaries)
    {
        using var memoryStream = new MemoryStream();
        using var writer = new StreamWriter(memoryStream, new UTF8Encoding(true), leaveOpen: true);

        writer.WriteLine("BloodGroupId,GroupCode,Description,TotalUnits,AvailableUnits,AllocatedUnits,ExpiringSoonUnits,ExpiredUnits");
        foreach (var item in summaries)
        {
            writer.WriteLine(string.Join(",",
                item.BloodGroupId,
                EscapeCsv(item.GroupCode),
                EscapeCsv(item.Description),
                item.TotalUnits,
                item.AvailableUnits,
                item.AllocatedUnits,
                item.ExpiringSoonUnits,
                item.ExpiredUnits));
        }

        writer.Flush();
        return memoryStream.ToArray();
    }

    public byte[] ExportDonorsToCsv(IEnumerable<Donor> donors)
    {
        using var memoryStream = new MemoryStream();
        using var writer = new StreamWriter(memoryStream, new UTF8Encoding(true), leaveOpen: true);

        writer.WriteLine("DonorId,FullName,BloodGroup,City,Phone,Email,LastDonationDate,IsEligible");
        foreach (var donor in donors)
        {
            writer.WriteLine(string.Join(",",
                donor.DonorId,
                EscapeCsv(donor.FullName),
                EscapeCsv(donor.BloodGroup?.GroupCode ?? donor.BloodGroupId.ToString()),
                EscapeCsv(donor.City),
                EscapeCsv(donor.Phone),
                EscapeCsv(donor.Email),
                donor.LastDonationDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Never",
                donor.IsEligible));
        }

        writer.Flush();
        return memoryStream.ToArray();
    }

    /// <summary>
    /// Parses CSV rows formatted as: UnitCode,BloodGroupId,DonorId,VolumeMl,CollectionDate(yyyy-MM-dd),ExpiryDate(yyyy-MM-dd)
    /// </summary>
    public async Task<IReadOnlyList<BloodUnit>> ParseBloodUnitsFromCsvAsync(Stream csvStream)
    {
        var units = new List<BloodUnit>();
        using var reader = new StreamReader(csvStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);

        string? line;
        var lineNumber = 0;
        while ((line = await reader.ReadLineAsync()) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (lineNumber == 1 && line.StartsWith("UnitCode", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var parts = line.Split(',');
            if (parts.Length < 6)
            {
                throw new FormatException($"CSV line {lineNumber} has fewer than 6 columns.");
            }

            units.Add(new BloodUnit
            {
                UnitCode = parts[0].Trim(),
                BloodGroupId = int.Parse(parts[1].Trim(), CultureInfo.InvariantCulture),
                DonorId = int.Parse(parts[2].Trim(), CultureInfo.InvariantCulture),
                VolumeMl = int.Parse(parts[3].Trim(), CultureInfo.InvariantCulture),
                CollectionDate = DateTime.ParseExact(parts[4].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                ExpiryDate = DateTime.ParseExact(parts[5].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Status = BloodUnitStatus.Available
            });
        }

        return units;
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        var escaped = value.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }
}

public class AuthService : IAuthService
{
    private readonly BloodBankDbContext _context;

    public AuthService(BloodBankDbContext context)
    {
        _context = context;
    }

    public async Task<UserAccount?> AuthenticateAsync(string email, string password)
    {
        var user = await _context.UserAccounts
            .Include(u => u.Donor)
            .Include(u => u.Hospital)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());

        if (user is null)
        {
            return null;
        }

        return DbInitializer.VerifyPassword(user, user.PasswordHash, password) ? user : null;
    }

    public async Task<UserAccount?> GetByIdAsync(int userAccountId) =>
        await _context.UserAccounts
            .Include(u => u.Donor)
            .Include(u => u.Hospital)
            .FirstOrDefaultAsync(u => u.UserAccountId == userAccountId);

    public async Task RegisterHospitalAsync(Hospital hospital, string email, string password)
    {
        var normalizedEmail = email.Trim().ToLower();
        if (await _context.UserAccounts.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
        {
            throw new DuplicateEntityException($"An account with email '{email}' already exists.");
        }

        var license = hospital.LicenseNumber.Trim().ToUpperInvariant();
        if (await _context.Hospitals.AnyAsync(h => h.LicenseNumber.ToUpper() == license))
        {
            throw new DuplicateEntityException($"A hospital with license number '{license}' already exists.");
        }

        var account = new UserAccount
        {
            Email = email.Trim(),
            FullName = hospital.Name.Trim(),
            Role = UserRole.Hospital
        };
        account.PasswordHash = DbInitializer.HashPassword(account, password);
        _context.UserAccounts.Add(account);
        await _context.SaveChangesAsync();

        hospital.LicenseNumber = license;
        hospital.UserAccountId = account.UserAccountId;
        _context.Hospitals.Add(hospital);
        await _context.SaveChangesAsync();
    }
}
