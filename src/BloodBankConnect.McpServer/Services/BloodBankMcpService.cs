using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Enums;

namespace BloodBankConnect.McpServer.Services;

public record McpToolDefinition(
    string Name,
    string Description,
    bool RequiresConfirmation,
    object InputSchema);

public record McpToolCallResult(
    string ToolName,
    bool Success,
    bool RequiresConfirmation,
    string Summary,
    object? Data);

public interface IBloodBankMcpService
{
    IReadOnlyList<McpToolDefinition> GetToolDefinitions();
    Task<IReadOnlyList<DonorDto>> FindEligibleDonorsAsync(string bloodGroup, string city);
    Task<IReadOnlyList<BloodGroupStockSummaryDto>> GetBloodStockAsync(string? bloodGroup = null);
    Task<McpToolCallResult> CallToolAsync(string toolName, JsonElement arguments, string? bearerToken = null);
    int? ResolveBloodGroupId(string? bloodGroupCode);
}

public class BloodBankMcpService : IBloodBankMcpService
{
    private static readonly Dictionary<string, int> BloodGroupMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["A+"] = 1, ["A-"] = 2,
        ["B+"] = 3, ["B-"] = 4,
        ["AB+"] = 5, ["AB-"] = 6,
        ["O+"] = 7, ["O-"] = 8
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IRagKnowledgeService _ragService;

    public BloodBankMcpService(IHttpClientFactory httpClientFactory, IRagKnowledgeService ragService)
    {
        _httpClientFactory = httpClientFactory;
        _ragService = ragService;
    }

    public int? ResolveBloodGroupId(string? bloodGroupCode)
    {
        if (string.IsNullOrWhiteSpace(bloodGroupCode)) return null;
        return BloodGroupMap.TryGetValue(bloodGroupCode.Trim(), out var id) ? id : null;
    }

    public IReadOnlyList<McpToolDefinition> GetToolDefinitions() => new List<McpToolDefinition>
    {
        new(
            "find_eligible_donors",
            "Finds eligible blood donors of a specified blood group (e.g., O-, A+, AB+) within a specified city.",
            RequiresConfirmation: false,
            InputSchema: new
            {
                type = "object",
                properties = new
                {
                    bloodGroup = new { type = "string", description = "ABO/Rh blood group code such as O-, A+, B+" },
                    city = new { type = "string", description = "City name to search, e.g., Chennai" }
                },
                required = new[] { "bloodGroup", "city" }
            }),
        new(
            "get_blood_stock_summary",
            "Retrieves current blood inventory stock summary (available, allocated, expiring soon) by blood group.",
            RequiresConfirmation: false,
            InputSchema: new
            {
                type = "object",
                properties = new
                {
                    bloodGroup = new { type = "string", description = "Optional blood group code filter, e.g., O-" }
                }
            }),
        new(
            "search_policy_knowledge",
            "Searches BloodBank Connect eligibility policies, storage/FEFO manuals, and FAQs with grounded citations.",
            RequiresConfirmation: false,
            InputSchema: new
            {
                type = "object",
                properties = new
                {
                    query = new { type = "string", description = "Policy or operational question" }
                },
                required = new[] { "query" }
            }),
        new(
            "create_urgent_blood_request",
            "Creates a hospital blood request. Requires explicit user confirmation (confirmed=true) before execution.",
            RequiresConfirmation: true,
            InputSchema: new
            {
                type = "object",
                properties = new
                {
                    hospitalId = new { type = "integer" },
                    bloodGroup = new { type = "string" },
                    unitsRequired = new { type = "integer" },
                    confirmed = new { type = "boolean", description = "Must be true after explicit user confirmation" }
                },
                required = new[] { "hospitalId", "bloodGroup", "unitsRequired", "confirmed" }
            })
    };

    public async Task<IReadOnlyList<DonorDto>> FindEligibleDonorsAsync(string bloodGroup, string city)
    {
        var groupId = ResolveBloodGroupId(bloodGroup)
            ?? throw new ArgumentException($"Unsupported blood group code '{bloodGroup}'. Valid codes: A+, A-, B+, B-, AB+, AB-, O+, O-.");

        var client = _httpClientFactory.CreateClient("GatewayClient");
        var url = $"gateway/donors/eligible?city={Uri.EscapeDataString(city.Trim())}&bloodGroupId={groupId}";
        var donors = await client.GetFromJsonAsync<List<DonorDto>>(url) ?? new List<DonorDto>();

        // Responsible AI data minimization: omit email & DOB from agent tool output
        return donors.Select(d => new DonorDto
        {
            DonorId = d.DonorId,
            FullName = d.FullName,
            Phone = d.Phone,
            City = d.City,
            BloodGroupId = d.BloodGroupId,
            BloodGroupCode = d.BloodGroupCode,
            LastDonationDate = d.LastDonationDate,
            IsEligible = d.IsEligible,
            CurrentlyEligible = d.CurrentlyEligible,
            Age = d.Age
        }).ToList();
    }

    public async Task<IReadOnlyList<BloodGroupStockSummaryDto>> GetBloodStockAsync(string? bloodGroup = null)
    {
        var client = _httpClientFactory.CreateClient("GatewayClient");
        var summaries = await client.GetFromJsonAsync<List<BloodGroupStockSummaryDto>>("gateway/inventory/summary")
            ?? new List<BloodGroupStockSummaryDto>();

        if (!string.IsNullOrWhiteSpace(bloodGroup))
        {
            summaries = summaries
                .Where(s => s.GroupCode.Equals(bloodGroup.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return summaries;
    }

    public async Task<McpToolCallResult> CallToolAsync(string toolName, JsonElement arguments, string? bearerToken = null)
    {
        switch (toolName)
        {
            case "find_eligible_donors":
            {
                var bg = GetString(arguments, "bloodGroup") ?? "O-";
                var city = GetString(arguments, "city") ?? string.Empty;
                var donors = await FindEligibleDonorsAsync(bg, city);
                return new McpToolCallResult(
                    toolName,
                    true,
                    false,
                    $"Found {donors.Count} eligible {bg.ToUpperInvariant()} donor(s) in '{city}'.",
                    donors);
            }
            case "get_blood_stock_summary":
            {
                var bg = GetString(arguments, "bloodGroup");
                var stock = await GetBloodStockAsync(bg);
                return new McpToolCallResult(
                    toolName,
                    true,
                    false,
                    $"Retrieved stock summary for {stock.Count} blood group(s).",
                    stock);
            }
            case "search_policy_knowledge":
            {
                var query = GetString(arguments, "query") ?? string.Empty;
                var rag = await _ragService.QueryAsync(query);
                return new McpToolCallResult(
                    toolName,
                    true,
                    false,
                    $"Retrieved {rag.Citations.Count} grounded policy/manual section(s).",
                    rag);
            }
            case "create_urgent_blood_request":
            {
                var hospitalId = GetInt(arguments, "hospitalId") ?? 1;
                var bg = GetString(arguments, "bloodGroup") ?? "O-";
                var units = GetInt(arguments, "unitsRequired") ?? 1;
                var confirmed = GetBool(arguments, "confirmed");

                var groupId = ResolveBloodGroupId(bg)
                    ?? throw new ArgumentException($"Invalid blood group '{bg}'.");

                if (!confirmed)
                {
                    return new McpToolCallResult(
                        toolName,
                        false,
                        RequiresConfirmation: true,
                        Summary: $"User confirmation required before submitting Urgent request for {units} unit(s) of {bg.ToUpperInvariant()} (Hospital #{hospitalId}).",
                        Data: new { hospitalId, bloodGroup = bg.ToUpperInvariant(), unitsRequired = units, action = "CreateUrgentBloodRequest" });
                }

                var client = _httpClientFactory.CreateClient("GatewayClient");
                using var req = new HttpRequestMessage(HttpMethod.Post, "gateway/requests")
                {
                    Content = JsonContent.Create(new CreateBloodRequestDto
                    {
                        HospitalId = hospitalId,
                        BloodGroupId = groupId,
                        UnitsRequired = units,
                        UrgencyLevel = RequestUrgency.Urgent,
                        RequiredByDate = DateTime.Today.AddDays(1),
                        Notes = "Created via MCP Server after explicit user confirmation"
                    })
                };
                if (!string.IsNullOrWhiteSpace(bearerToken))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
                }

                var resp = await client.SendAsync(req);
                if (!resp.IsSuccessStatusCode)
                {
                    var err = await resp.Content.ReadAsStringAsync();
                    return new McpToolCallResult(toolName, false, false, $"Request failed ({(int)resp.StatusCode}): {err}", null);
                }

                var created = await resp.Content.ReadFromJsonAsync<BloodRequestDto>();
                return new McpToolCallResult(toolName, true, false, $"Created Urgent Request #{created?.RequestId}.", created);
            }
            default:
                throw new InvalidOperationException($"Unknown MCP tool '{toolName}'.");
        }
    }

    private static string? GetString(JsonElement el, string prop) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String
            ? val.GetString()
            : null;

    private static int? GetInt(JsonElement el, string prop) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var val) && val.TryGetInt32(out var num)
            ? num
            : null;

    private static bool GetBool(JsonElement el, string prop) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var val) && val.ValueKind is JsonValueKind.True or JsonValueKind.False && val.GetBoolean();
}
