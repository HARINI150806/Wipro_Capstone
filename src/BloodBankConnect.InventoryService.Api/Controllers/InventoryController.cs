using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.InventoryService.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BloodBankConnect.InventoryService.Api.Controllers;

[ApiController]
[Route("api/inventory")]
public class InventoryController : ControllerBase
{
    private readonly IInventoryDomainService _inventoryService;
    private readonly IConfiguration _configuration;

    public InventoryController(IInventoryDomainService inventoryService, IConfiguration configuration)
    {
        _inventoryService = inventoryService;
        _configuration = configuration;
    }

    [HttpGet("bloodgroups")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<BloodGroupDto>>> GetBloodGroups() =>
        Ok(await _inventoryService.GetBloodGroupsAsync());

    [HttpGet("summary")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<BloodGroupStockSummaryDto>>> GetSummary() =>
        Ok(await _inventoryService.GetStockSummaryAsync());

    [HttpGet("units")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<BloodUnitDto>>> GetUnits([FromQuery] string? groupCode) =>
        Ok(await _inventoryService.GetAllUnitsAsync(groupCode));

    [HttpPost("units")]
    [Authorize(Roles = RoleNames.Admin)]
    [ProducesResponseType(typeof(BloodUnitDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<BloodUnitDto>> AddUnit([FromBody] CreateBloodUnitDto dto)
    {
        try
        {
            var created = await _inventoryService.AddUnitAsync(dto);
            return CreatedAtAction(nameof(GetUnits), new { groupCode = created.BloodGroupCode }, created);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = OutputEncodingHelper.EncodeForHtml(ex.Message) });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = OutputEncodingHelper.EncodeForHtml(ex.Message) });
        }
    }

    [HttpPost("allocate")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<AllocateUnitsResponseDto>> Allocate([FromBody] AllocateUnitsRequestDto request) =>
        Ok(await _inventoryService.AllocateFefoAsync(request));

    [HttpPost("flag-expiring")]
    [AllowAnonymous] // Invoked by Admin or internal Timer Azure Function (protected by APIM/Function key in prod)
    public async Task<ActionResult<ExpiryCheckResponseDto>> FlagExpiring([FromQuery] int? days = null)
    {
        var windowDays = days ?? _configuration.GetValue<int?>("BloodBank:NearExpiryDays") ?? 7;
        return Ok(await _inventoryService.FlagNearAndPastExpiryAsync(windowDays));
    }
}
