using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.RequestService.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BloodBankConnect.RequestService.Api.Controllers;

[ApiController]
[Route("api/requests")]
public class RequestsController : ControllerBase
{
    private readonly IRequestDomainService _requestService;

    public RequestsController(IRequestDomainService requestService) => _requestService = requestService;

    [HttpGet("hospitals")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<HospitalDto>>> GetHospitals() =>
        Ok(await _requestService.GetHospitalsAsync());

    [HttpPost("hospitals")]
    [AllowAnonymous]
    public async Task<ActionResult<HospitalDto>> RegisterHospital([FromBody] RegisterHospitalDto dto)
    {
        try
        {
            var created = await _requestService.RegisterHospitalAsync(dto);
            return Created(string.Empty, created);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = OutputEncodingHelper.EncodeForHtml(ex.Message) });
        }
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<BloodRequestDto>>> GetAll() =>
        Ok(await _requestService.GetAllAsync());

    [HttpGet("{id:int:min(1)}")]
    [AllowAnonymous]
    public async Task<ActionResult<BloodRequestDto>> GetById(int id)
    {
        var req = await _requestService.GetByIdAsync(id);
        return req is null ? NotFound() : Ok(req);
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Hospital}")]
    [ProducesResponseType(typeof(BloodRequestDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<BloodRequestDto>> Create([FromBody] CreateBloodRequestDto dto)
    {
        try
        {
            var created = await _requestService.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.RequestId }, created);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = OutputEncodingHelper.EncodeForHtml(ex.Message) });
        }
    }

    [HttpPost("{id:int:min(1)}/fulfill")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<BloodRequestDto>> Fulfill(int id)
    {
        try
        {
            var authHeader = Request.Headers.Authorization.ToString();
            var token = authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authHeader["Bearer ".Length..].Trim()
                : null;

            var updated = await _requestService.FulfillAsync(id, token);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = OutputEncodingHelper.EncodeForHtml(ex.Message) });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = OutputEncodingHelper.EncodeForHtml(ex.Message) });
        }
    }
}
