using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Enums;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.DonorService.Api.Data;
using BloodBankConnect.DonorService.Api.Models;
using BloodBankConnect.DonorService.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.DonorService.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IJwtTokenService _tokenService;

    public AuthController(IJwtTokenService tokenService) => _tokenService = tokenService;

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        var result = await _tokenService.AuthenticateAsync(request);
        return result is null ? Unauthorized(new { message = "Invalid credentials." }) : Ok(result);
    }

    [HttpPost("register-hospital")]
    [AllowAnonymous]
    public async Task<IActionResult> RegisterHospital([FromBody] RegisterHospitalAccountDto request)
    {
        try
        {
            await _tokenService.RegisterHospitalAccountAsync(request);
            return Created(string.Empty, new { message = "Hospital login account created." });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = OutputEncodingHelper.EncodeForHtml(ex.Message) });
        }
    }
}

[ApiController]
[Route("api/donors")]
public class DonorsController : ControllerBase
{
    private readonly IDonorDomainService _donorService;
    private readonly ISmsAlertService _smsAlertService;

    public DonorsController(IDonorDomainService donorService, ISmsAlertService smsAlertService)
    {
        _donorService = donorService;
        _smsAlertService = smsAlertService;
    }

    [HttpGet("sms-feature-status")]
    [AllowAnonymous]
    public async Task<IActionResult> GetSmsFeatureStatus() =>
        Ok(new
        {
            featureFlag = "SmsAlerts",
            enabled = await _smsAlertService.IsSmsFeatureEnabledAsync(),
            smsKeyConfigured = _smsAlertService.IsSmsKeyConfigured()
        });

    [HttpGet]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Hospital}")]
    public async Task<ActionResult<IReadOnlyList<DonorDto>>> GetAll() =>
        Ok(await _donorService.GetAllAsync());

    [HttpGet("{id:int:min(1)}")]
    [Authorize]
    public async Task<ActionResult<DonorDto>> GetById(int id)
    {
        var donor = await _donorService.GetByIdAsync(id);
        return donor is null ? NotFound() : Ok(donor);
    }

    [HttpGet("eligible")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<DonorDto>>> FindEligible([FromQuery] string? city, [FromQuery] int? bloodGroupId) =>
        Ok(await _donorService.FindEligibleAsync(city, bloodGroupId));

    [HttpGet("check-email")]
    [AllowAnonymous]
    public async Task<ActionResult<bool>> IsEmailAvailable([FromQuery] string email) =>
        Ok(await _donorService.IsEmailAvailableAsync(email));

    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType(typeof(DonorDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DonorDto>> Register([FromBody] RegisterDonorDto dto)
    {
        try
        {
            var created = await _donorService.RegisterAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.DonorId }, created);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = OutputEncodingHelper.EncodeForHtml(ex.Message) });
        }
    }

    [HttpPost("{id:int:min(1)}/record-donation")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> RecordDonation(int id, [FromQuery] DateTime collectionDate)
    {
        var updated = await _donorService.RecordDonationAsync(id, collectionDate);
        return updated ? NoContent() : NotFound();
    }
}

[ApiController]
[Route("api/camps")]
public class CampsController : ControllerBase
{
    private readonly DonorDbContext _db;

    public CampsController(DonorDbContext db) => _db = db;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<DonationCampDto>>> GetAll([FromQuery] int? year)
    {
        var query = _db.DonationCamps.Include(c => c.Registrations).AsNoTracking().AsQueryable();
        if (year.HasValue)
        {
            query = query.Where(c => c.CampDate.Year == year.Value);
        }

        var camps = await query.OrderBy(c => c.CampDate).ToListAsync();
        return Ok(camps.Select(c => new DonationCampDto
        {
            CampId = c.CampId,
            Title = c.Title,
            City = c.City,
            Venue = c.Venue,
            CampDate = c.CampDate,
            TargetUnits = c.TargetUnits,
            Status = c.Status,
            RegisteredDonorsCount = c.Registrations.Count
        }).ToList());
    }

    [HttpGet("{id:int:min(1)}")]
    [AllowAnonymous]
    public async Task<ActionResult<DonationCampDto>> GetById(int id)
    {
        var camp = await _db.DonationCamps
            .Include(c => c.Registrations)
                .ThenInclude(r => r.Donor)
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CampId == id);

        if (camp is null) return NotFound();

        return Ok(new DonationCampDto
        {
            CampId = camp.CampId,
            Title = camp.Title,
            City = camp.City,
            Venue = camp.Venue,
            CampDate = camp.CampDate,
            TargetUnits = camp.TargetUnits,
            Status = camp.Status,
            RegisteredDonorsCount = camp.Registrations.Count,
            Registrations = camp.Registrations.Select(r => new CampRegistrationDto
            {
                CampRegistrationId = r.CampRegistrationId,
                DonorId = r.DonorId,
                DonorName = r.Donor?.FullName ?? string.Empty,
                BloodGroupCode = r.Donor?.BloodGroupCode ?? string.Empty,
                DonorCity = r.Donor?.City ?? string.Empty,
                RegisteredAt = r.RegisteredAt,
                AttendanceStatus = r.AttendanceStatus
            }).ToList()
        });
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<DonationCampDto>> Create([FromBody] CreateCampDto dto)
    {
        var camp = new DonationCampEntity
        {
            Title = dto.Title.Trim(),
            City = dto.City.Trim(),
            Venue = dto.Venue.Trim(),
            CampDate = dto.CampDate.Date,
            TargetUnits = dto.TargetUnits,
            Status = CampStatus.Scheduled
        };

        _db.DonationCamps.Add(camp);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = camp.CampId }, new DonationCampDto
        {
            CampId = camp.CampId,
            Title = camp.Title,
            City = camp.City,
            Venue = camp.Venue,
            CampDate = camp.CampDate,
            TargetUnits = camp.TargetUnits,
            Status = camp.Status
        });
    }

    [HttpPost("{id:int:min(1)}/register")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Donor}")]
    public async Task<IActionResult> RegisterDonor(int id, [FromBody] RegisterForCampDto dto)
    {
        var camp = await _db.DonationCamps.FirstOrDefaultAsync(c => c.CampId == id);
        if (camp is null) return NotFound(new { message = "Camp not found." });

        var donor = await _db.Donors.FirstOrDefaultAsync(d => d.DonorId == dto.DonorId);
        if (donor is null) return NotFound(new { message = "Donor not found." });

        if (!donor.IsEligible || !donor.MeetsCooldownRule(camp.CampDate))
        {
            return BadRequest(new { message = "Donor is not eligible for this camp." });
        }

        if (await _db.CampRegistrations.AnyAsync(r => r.CampId == id && r.DonorId == dto.DonorId))
        {
            return Conflict(new { message = "Donor is already registered for this camp." });
        }

        _db.CampRegistrations.Add(new CampRegistrationEntity
        {
            CampId = id,
            DonorId = dto.DonorId,
            RegisteredAt = DateTime.UtcNow,
            AttendanceStatus = AttendanceStatus.Registered
        });
        await _db.SaveChangesAsync();
        return Ok(new { message = "Donor registered for camp." });
    }
}
