using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Azure.Core;
using Azure.Identity;
using BloodBankConnect.Contracts.Dtos;

namespace BloodBankConnect.McpServer.Services;

public record AgentRunRequest(string Prompt, bool ConfirmedAction = false);

public record AgentRunResponse(
    string Mode,
    string Answer,
    IReadOnlyList<McpToolCallResult> ToolCalls,
    IReadOnlyList<DonorDto> MatchedDonors,
    IReadOnlyList<RagCitation> Citations,
    bool RequiresConfirmation);

public interface IFoundryAgentService
{
    Task<AgentRunResponse> RunAsync(AgentRunRequest request, string? bearerToken = null);
}

/// <summary>
/// Microsoft Foundry Agent that completes end-to-end donor & stock matching tasks
/// by orchestrating BloodBank Connect MCP tools (uses Microsoft Foundry Chat Completions
/// when configured, or deterministic MCP orchestration when running offline).
/// </summary>
public partial class FoundryAgentService : IFoundryAgentService
{
    private readonly IBloodBankMcpService _mcpService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<FoundryAgentService> _logger;

    [GeneratedRegex(@"\b(AB|A|B|O)[+-]", RegexOptions.IgnoreCase)]
    private static partial Regex BloodGroupPattern();

    [GeneratedRegex(@"\bin\s+([A-Za-z][A-Za-z\s]{1,30}?)(?:\s+and\b|\s+for\b|[?.!,]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex CityPattern();

    public FoundryAgentService(
        IBloodBankMcpService mcpService,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<FoundryAgentService> logger)
    {
        _mcpService = mcpService;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<AgentRunResponse> RunAsync(AgentRunRequest request, string? bearerToken = null)
    {
        var foundryEndpoint = _configuration["Foundry:Endpoint"];
        var foundryDeployment = _configuration["Foundry:Deployment"];

        if (!string.IsNullOrWhiteSpace(foundryEndpoint) && !string.IsNullOrWhiteSpace(foundryDeployment))
        {
            try
            {
                return await RunWithMicrosoftFoundryAsync(request, foundryEndpoint, foundryDeployment, bearerToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Microsoft Foundry endpoint unavailable; falling back to local MCP tool orchestrator.");
            }
        }

        return await RunWithLocalMcpOrchestratorAsync(request, bearerToken);
    }

    private async Task<AgentRunResponse> RunWithMicrosoftFoundryAsync(
        AgentRunRequest request,
        string endpoint,
        string deployment,
        string? bearerToken)
    {
        var client = _httpClientFactory.CreateClient();
        var url = $"{endpoint.TrimEnd('/')}/openai/deployments/{deployment}/chat/completions?api-version=2024-06-01";

        var toolsPayload = _mcpService.GetToolDefinitions().Select(t => new
        {
            type = "function",
            function = new
            {
                name = t.Name,
                description = t.Description,
                parameters = t.InputSchema
            }
        }).ToList();

        var messages = new List<object>
        {
            new
            {
                role = "system",
                content = "You are the BloodBank Connect Agent. Always use the provided MCP tools to find eligible donors, check blood stock, or cite policy documents. Never fabricate donor data. State-changing actions require user confirmation."
            },
            new { role = "user", content = request.Prompt }
        };

        var apiKey = _configuration["Foundry:ApiKey"];
        async Task<HttpResponseMessage> SendFoundryAsync(object body)
        {
            using var httpReq = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(body)
            };
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                httpReq.Headers.Add("api-key", apiKey);
            }
            else
            {
                var token = await new DefaultAzureCredential().GetTokenAsync(
                    new TokenRequestContext(new[] { "https://cognitiveservices.azure.com/.default" }));
                httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            }
            return await client.SendAsync(httpReq);
        }

        var firstResp = await SendFoundryAsync(new { messages, tools = toolsPayload, tool_choice = "auto" });
        firstResp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await firstResp.Content.ReadAsStringAsync());

        var choiceMsg = doc.RootElement.GetProperty("choices")[0].GetProperty("message");
        var toolCallsExecuted = new List<McpToolCallResult>();
        var donors = new List<DonorDto>();
        var citations = new List<RagCitation>();
        var requiresConfirmation = false;

        if (choiceMsg.TryGetProperty("tool_calls", out var tcArray) && tcArray.GetArrayLength() > 0)
        {
            messages.Add(JsonSerializer.Deserialize<object>(choiceMsg.GetRawText())!);

            foreach (var tc in tcArray.EnumerateArray())
            {
                var fnName = tc.GetProperty("function").GetProperty("name").GetString()!;
                var argsJson = tc.GetProperty("function").GetProperty("arguments").GetString() ?? "{}";
                using var argsDoc = JsonDocument.Parse(argsJson);

                var toolResult = await _mcpService.CallToolAsync(fnName, argsDoc.RootElement, bearerToken);
                toolCallsExecuted.Add(toolResult);
                requiresConfirmation |= toolResult.RequiresConfirmation;

                if (toolResult.Data is IReadOnlyList<DonorDto> dList) donors.AddRange(dList);
                if (toolResult.Data is RagAnswerResult rag) citations.AddRange(rag.Citations);

                messages.Add(new
                {
                    role = "tool",
                    tool_call_id = tc.GetProperty("id").GetString(),
                    content = JsonSerializer.Serialize(toolResult)
                });
            }

            var secondResp = await SendFoundryAsync(new { messages });
            secondResp.EnsureSuccessStatusCode();
            using var doc2 = JsonDocument.Parse(await secondResp.Content.ReadAsStringAsync());
            var finalAnswer = doc2.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;

            return new AgentRunResponse("MicrosoftFoundry+MCP", finalAnswer, toolCallsExecuted, donors, citations, requiresConfirmation);
        }

        var directContent = choiceMsg.TryGetProperty("content", out var cProp) ? cProp.GetString() ?? string.Empty : string.Empty;
        return new AgentRunResponse("MicrosoftFoundry", directContent, toolCallsExecuted, donors, citations, false);
    }

    private async Task<AgentRunResponse> RunWithLocalMcpOrchestratorAsync(AgentRunRequest request, string? bearerToken)
    {
        var prompt = request.Prompt.Trim();
        var toolResults = new List<McpToolCallResult>();
        var donors = new List<DonorDto>();
        var citations = new List<RagCitation>();
        var requiresConfirmation = false;
        var summaryBuilder = new StringBuilder();

        var bgMatch = BloodGroupPattern().Match(prompt);
        var bloodGroup = bgMatch.Success ? bgMatch.Value.ToUpperInvariant() : "O-";
        var cityMatch = CityPattern().Match(prompt);
        var city = cityMatch.Success ? cityMatch.Groups[1].Value.Trim() : "Chennai";

        var asksForDonors = prompt.Contains("donor", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("eligible", StringComparison.OrdinalIgnoreCase)
            || bgMatch.Success;
        var asksForStock = prompt.Contains("stock", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("unit", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("inventory", StringComparison.OrdinalIgnoreCase);
        var asksForPolicy = prompt.Contains("policy", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("rule", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("cooldown", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("fefo", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("age", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("faq", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("expiry", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("confirm", StringComparison.OrdinalIgnoreCase);
        var asksToCreateRequest = prompt.Contains("create request", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("raise request", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("submit request", StringComparison.OrdinalIgnoreCase);

        if (asksForDonors)
        {
            using var argsDoc = JsonDocument.Parse(JsonSerializer.Serialize(new { bloodGroup, city }));
            var result = await _mcpService.CallToolAsync("find_eligible_donors", argsDoc.RootElement, bearerToken);
            toolResults.Add(result);
            if (result.Data is IReadOnlyList<DonorDto> dList)
            {
                donors.AddRange(dList);
                summaryBuilder.AppendLine($"• {result.Summary}");
            }
        }

        if (asksForStock || asksForDonors)
        {
            using var argsDoc = JsonDocument.Parse(JsonSerializer.Serialize(new { bloodGroup }));
            var stockResult = await _mcpService.CallToolAsync("get_blood_stock_summary", argsDoc.RootElement, bearerToken);
            toolResults.Add(stockResult);
            if (stockResult.Data is IReadOnlyList<BloodGroupStockSummaryDto> stockList && stockList.Count > 0)
            {
                var item = stockList[0];
                summaryBuilder.AppendLine($"• Current {item.GroupCode} inventory: {item.AvailableUnits} available unit(s), {item.ExpiringSoonUnits} expiring soon.");
            }
        }

        if (asksForPolicy || toolResults.Count == 0)
        {
            using var argsDoc = JsonDocument.Parse(JsonSerializer.Serialize(new { query = prompt }));
            var ragResult = await _mcpService.CallToolAsync("search_policy_knowledge", argsDoc.RootElement, bearerToken);
            toolResults.Add(ragResult);
            if (ragResult.Data is RagAnswerResult rag)
            {
                citations.AddRange(rag.Citations);
                summaryBuilder.AppendLine(rag.Answer);
            }
        }

        if (asksToCreateRequest)
        {
            using var argsDoc = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                hospitalId = 1,
                bloodGroup,
                unitsRequired = 2,
                confirmed = request.ConfirmedAction
            }));
            var reqResult = await _mcpService.CallToolAsync("create_urgent_blood_request", argsDoc.RootElement, bearerToken);
            toolResults.Add(reqResult);
            requiresConfirmation = reqResult.RequiresConfirmation;
            summaryBuilder.AppendLine($"• {reqResult.Summary}");
        }

        return new AgentRunResponse(
            "LocalMcpOrchestrator (Foundry-Compatible)",
            summaryBuilder.ToString().Trim(),
            toolResults,
            donors,
            citations,
            requiresConfirmation);
    }
}
