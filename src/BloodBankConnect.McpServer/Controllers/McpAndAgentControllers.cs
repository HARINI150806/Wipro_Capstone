using System.Text.Json;
using BloodBankConnect.McpServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace BloodBankConnect.McpServer.Controllers;

public record JsonRpcRequest(string Jsonrpc, object? Id, string Method, JsonElement? Params);
public record RagSearchRequest(string Query, int TopK = 3);
public record CreateRequestToolPayload(int HospitalId, string BloodGroup, int UnitsRequired, bool Confirmed = false);

/// <summary>
/// Exposes REST endpoints and JSON-RPC 2.0 MCP endpoint (/mcp) for BloodBank Connect tools.
/// </summary>
[ApiController]
public class McpController : ControllerBase
{
    private readonly IBloodBankMcpService _mcpService;
    private readonly IRagKnowledgeService _ragService;

    public McpController(IBloodBankMcpService mcpService, IRagKnowledgeService ragService)
    {
        _mcpService = mcpService;
        _ragService = ragService;
    }

    [HttpGet("api/mcp/tools")]
    public IActionResult ListTools() => Ok(_mcpService.GetToolDefinitions());

    // REST Endpoint 1 exposed as MCP Tool: Find eligible donors of a blood group within a city
    [HttpGet("api/mcp/tools/eligible-donors")]
    public async Task<IActionResult> FindEligibleDonors([FromQuery] string bloodGroup = "O-", [FromQuery] string city = "Chennai")
    {
        try
        {
            var donors = await _mcpService.FindEligibleDonorsAsync(bloodGroup, city);
            return Ok(new { bloodGroup = bloodGroup.ToUpperInvariant(), city, count = donors.Count, donors });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // REST Endpoint 2 exposed as MCP Tool: Blood stock summary
    [HttpGet("api/mcp/tools/blood-stock")]
    public async Task<IActionResult> GetBloodStock([FromQuery] string? bloodGroup = null) =>
        Ok(await _mcpService.GetBloodStockAsync(bloodGroup));

    // REST Endpoint 3 exposed as MCP Tool: Grounded RAG Search
    [HttpPost("api/mcp/tools/rag-search")]
    public async Task<IActionResult> SearchKnowledge([FromBody] RagSearchRequest request) =>
        Ok(await _ragService.QueryAsync(request.Query, request.TopK));

    // REST Endpoint 4 exposed as MCP Tool: Confirmation-gated request creation
    [HttpPost("api/mcp/tools/create-request")]
    public async Task<IActionResult> CreateRequest([FromBody] CreateRequestToolPayload payload)
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            hospitalId = payload.HospitalId,
            bloodGroup = payload.BloodGroup,
            unitsRequired = payload.UnitsRequired,
            confirmed = payload.Confirmed
        }));

        var authHeader = Request.Headers.Authorization.ToString();
        var token = authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? authHeader["Bearer ".Length..].Trim()
            : null;

        var result = await _mcpService.CallToolAsync("create_urgent_blood_request", doc.RootElement, token);
        return result.RequiresConfirmation ? StatusCode(StatusCodes.Status409Conflict, result) : Ok(result);
    }

    // Standard JSON-RPC 2.0 MCP Server endpoint
    [HttpPost("mcp")]
    public async Task<IActionResult> HandleMcpRpc([FromBody] JsonRpcRequest rpc)
    {
        switch (rpc.Method)
        {
            case "initialize":
                return Ok(new
                {
                    jsonrpc = "2.0",
                    id = rpc.Id,
                    result = new
                    {
                        protocolVersion = "2024-11-05",
                        serverInfo = new { name = "bloodbank-connect-mcp", version = "1.0.0" },
                        capabilities = new { tools = new { } }
                    }
                });

            case "tools/list":
                return Ok(new
                {
                    jsonrpc = "2.0",
                    id = rpc.Id,
                    result = new { tools = _mcpService.GetToolDefinitions() }
                });

            case "tools/call":
                if (!rpc.Params.HasValue || !rpc.Params.Value.TryGetProperty("name", out var nameEl))
                {
                    return BadRequest(new { jsonrpc = "2.0", id = rpc.Id, error = new { code = -32602, message = "Missing tool name." } });
                }

                var toolName = nameEl.GetString()!;
                var args = rpc.Params.Value.TryGetProperty("arguments", out var argsEl)
                    ? argsEl
                    : JsonDocument.Parse("{}").RootElement;

                var authHeader = Request.Headers.Authorization.ToString();
                var token = authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? authHeader["Bearer ".Length..].Trim()
                    : null;

                var toolResult = await _mcpService.CallToolAsync(toolName, args, token);
                return Ok(new
                {
                    jsonrpc = "2.0",
                    id = rpc.Id,
                    result = new
                    {
                        isError = !toolResult.Success,
                        content = new[]
                        {
                            new { type = "text", text = JsonSerializer.Serialize(toolResult) }
                        }
                    }
                });

            default:
                return Ok(new
                {
                    jsonrpc = "2.0",
                    id = rpc.Id,
                    error = new { code = -32601, message = $"Method '{rpc.Method}' not found." }
                });
        }
    }
}

[ApiController]
[Route("api/agent")]
public class AgentController : ControllerBase
{
    private readonly IFoundryAgentService _agentService;

    public AgentController(IFoundryAgentService agentService) => _agentService = agentService;

    [HttpPost("run")]
    public async Task<ActionResult<AgentRunResponse>> Run([FromBody] AgentRunRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            return BadRequest(new { message = "Prompt is required." });
        }

        var authHeader = Request.Headers.Authorization.ToString();
        var token = authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? authHeader["Bearer ".Length..].Trim()
            : null;

        return Ok(await _agentService.RunAsync(request, token));
    }
}
