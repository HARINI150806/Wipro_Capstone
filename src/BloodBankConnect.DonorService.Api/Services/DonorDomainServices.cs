using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Enums;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.DonorService.Api.Data;
using BloodBankConnect.DonorService.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace BloodBankConnect.DonorService.Api.Services;

public interface IDonorDomainService
{
    Task<IReadOnlyList<DonorDto>> GetAllAsync();
    Task<DonorDto?> GetByIdAsync(int id);
    Task<bool> IsEmailAvailableAsync(string email);
    Task<DonorDto> RegisterAsync(RegisterDonorDto dto);
    Task<IReadOnlyList<DonorDto>> FindEligibleAsync(string? city, int? bloodGroupId);
    Task<bool> RecordDonationAsync(int donorId, DateTime collectionDate);
}

public class DonorDomainService : IDonorDomainService
{
    private readonly DonorDbContext _db;

    public DonorDomainService(DonorDbContext db) => _db = db;

    public async Task<IReadOnlyList<DonorDto>> GetAllAsync()
    {
        var donors = await _db.Donors.AsNoTracking().OrderBy(d => d.FullName).ToListAsync();
        return donors.Select(MapToDto).ToList();
    }

    public async Task<DonorDto?> GetByIdAsync(int id)
    {
        var donor = await _db.Donors.AsNoTracking().FirstOrDefaultAsync(d => d.DonorId == id);
        return donor is null ? null : MapToDto(donor);
    }

    public async Task<bool> IsEmailAvailableAsync(string email) =>
        !await _db.Donors.AnyAsync(d => d.Email.ToLower() == email.Trim().ToLower())
        && !await _db.UserAccounts.AnyAsync(u => u.Email.ToLower() == email.Trim().ToLower());

    public async Task<DonorDto> RegisterAsync(RegisterDonorDto dto)
    {
        if (!await IsEmailAvailableAsync(dto.Email))
        {
            throw new InvalidOperationException($"An account or donor with email '{dto.Email}' already exists.");
        }

        int? userAccountId = null;
        if (!string.IsNullOrWhiteSpace(dto.Password))
        {
            var hasher = new PasswordHasher<UserAccountEntity>();
            var userAccount = new UserAccountEntity
            {
                Email = dto.Email.Trim(),
                FullName = dto.FullName.Trim(),
                Role = UserRole.Donor
            };
            userAccount.PasswordHash = hasher.HashPassword(userAccount, dto.Password);
            _db.UserAccounts.Add(userAccount);
            await _db.SaveChangesAsync();
            userAccountId = userAccount.UserAccountId;
        }

        var entity = new DonorEntity
        {
            FullName = dto.FullName.Trim(),
            Email = dto.Email.Trim(),
            Phone = dto.Phone.Trim(),
            DateOfBirth = dto.DateOfBirth.Date,
            LastDonationDate = dto.LastDonationDate?.Date,
            City = dto.City.Trim(),
            BloodGroupId = dto.BloodGroupId,
            BloodGroupCode = DonorDbSeeder.GetBloodGroupCode(dto.BloodGroupId),
            IsEligible = dto.IsEligible,
            UserAccountId = userAccountId
        };

        if (!entity.MeetsCooldownRule(DateTime.Today))
        {
            entity.IsEligible = false;
        }

        _db.Donors.Add(entity);
        await _db.SaveChangesAsync();
        return MapToDto(entity);
    }

    public async Task<IReadOnlyList<DonorDto>> FindEligibleAsync(string? city, int? bloodGroupId)
    {
        var query = _db.Donors.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(city))
        {
            var normalized = city.Trim().ToLower();
            query = query.Where(d => d.City.ToLower().Contains(normalized));
        }

        if (bloodGroupId.HasValue && bloodGroupId.Value > 0)
        {
            query = query.Where(d => d.BloodGroupId == bloodGroupId.Value);
        }

        var candidates = await query.OrderBy(d => d.FullName).ToListAsync();
        return candidates
            .Where(d => d.IsEligible && d.CalculateAge() is >= 18 and <= 65 && d.MeetsCooldownRule())
            .Select(MapToDto)
            .ToList();
    }

    public async Task<bool> RecordDonationAsync(int donorId, DateTime collectionDate)
    {
        var donor = await _db.Donors.FirstOrDefaultAsync(d => d.DonorId == donorId);
        if (donor is null) return false;

        if (!donor.LastDonationDate.HasValue || collectionDate.Date > donor.LastDonationDate.Value.Date)
        {
            donor.LastDonationDate = collectionDate.Date;
        }

        if (!donor.MeetsCooldownRule(DateTime.Today))
        {
            donor.IsEligible = false;
        }

        await _db.SaveChangesAsync();
        return true;
    }

    private static DonorDto MapToDto(DonorEntity d) => new()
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
        BloodGroupCode = d.BloodGroupCode,
        Age = d.CalculateAge(),
        CurrentlyEligible = d.IsEligible && d.CalculateAge() is >= 18 and <= 65 && d.MeetsCooldownRule()
    };
}

public interface IJwtTokenService
{
    Task<LoginResponseDto?> AuthenticateAsync(LoginRequestDto request);
    Task RegisterHospitalAccountAsync(RegisterHospitalAccountDto dto);
}

public class JwtTokenService : IJwtTokenService
{
    private readonly DonorDbContext _db;
    private readonly IConfiguration _configuration;

    public JwtTokenService(DonorDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    public async Task RegisterHospitalAccountAsync(RegisterHospitalAccountDto dto)
    {
        var normalized = dto.Email.Trim().ToLower();
        if (await _db.UserAccounts.AnyAsync(u => u.Email.ToLower() == normalized))
        {
            throw new InvalidOperationException($"An account with email '{dto.Email}' already exists.");
        }

        var hasher = new PasswordHasher<UserAccountEntity>();
        var account = new UserAccountEntity
        {
            Email = dto.Email.Trim(),
            FullName = dto.FullName.Trim(),
            Role = UserRole.Hospital,
            LinkedHospitalId = dto.HospitalId
        };
        account.PasswordHash = hasher.HashPassword(account, dto.Password);

        _db.UserAccounts.Add(account);
        await _db.SaveChangesAsync();
    }

    public async Task<LoginResponseDto?> AuthenticateAsync(LoginRequestDto request)
    {
        var user = await _db.UserAccounts
            .Include(u => u.Donor)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.Trim().ToLower());

        if (user is null) return null;

        var hasher = new PasswordHasher<UserAccountEntity>();
        var verify = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verify == PasswordVerificationResult.Failed) return null;

        var jwtSettings = JwtConfigurationHelper.ReadJwtSettings(_configuration);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(jwtSettings.ExpiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserAccountId.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.NameIdentifier, user.UserAccountId.ToString()),
            new(ClaimTypes.Name, user.Email),
            new(ClaimTypes.GivenName, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        if (user.Donor is not null)
        {
            claims.Add(new Claim("DonorId", user.Donor.DonorId.ToString()));
        }

        if (user.LinkedHospitalId.HasValue)
        {
            claims.Add(new Claim("HospitalId", user.LinkedHospitalId.Value.ToString()));
        }

        var token = new JwtSecurityToken(
            issuer: jwtSettings.Issuer,
            audience: jwtSettings.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        return new LoginResponseDto
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            ExpiresAtUtc = expires,
            Email = user.Email,
            FullName = user.FullName,
            Role = user.Role.ToString(),
            DonorId = user.Donor?.DonorId,
            HospitalId = user.LinkedHospitalId
        };
    }
}
