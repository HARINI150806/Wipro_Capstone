using System.Net.Http.Headers;
using System.Net.Http.Json;
using BloodBankConnect.Contracts.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace BloodBankConnect.Web.Controllers;

public class AgentController : Controller
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;

    public AgentController(IConfiguration configuration, IHttpClientFactory httpClientFactory)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    [HttpGet]
    public IActionResult Index() =>
        View(new AgentPageViewModel
        {
            Prompt = "Find eligible O- donors in Chennai"
        });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(AgentPageViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Prompt))
        {
            ModelState.AddModelError(nameof(model.Prompt), "Please enter a question or task for the agent.");
            return View(model);
        }

        var useGateway = _configuration.GetValue<bool>("ApiGateway:UseGateway");
        var baseUrl = useGateway
            ? (_configuration["ApiGateway:BaseUrl"] ?? "http://localhost:5200/")
            : (_configuration["McpServer:BaseUrl"] ?? "http://localhost:5204/");
        var endpoint = useGateway ? "gateway/agent/run" : "api/agent/run";

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.BaseAddress = new Uri(baseUrl);

            using var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = JsonContent.Create(new { prompt = model.Prompt, confirmedAction = model.ConfirmedAction })
            };

            var token = HttpContext.Session.GetString("JwtToken") ?? User.FindFirst("JwtToken")?.Value;
            if (!string.IsNullOrWhiteSpace(token))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            var response = await client.SendAsync(req);
            response.EnsureSuccessStatusCode();
            model.Result = await response.Content.ReadFromJsonAsync<AgentRunViewModel>();
        }
        catch (Exception ex)
        {
            model.ErrorMessage = $"Could not reach MCP/Agent service at {baseUrl}{endpoint}: {ex.Message}";
        }

        return View(model);
    }
}

public class AgentPageViewModel
{
    public string Prompt { get; set; } = string.Empty;
    public bool ConfirmedAction { get; set; }
    public AgentRunViewModel? Result { get; set; }
    public string? ErrorMessage { get; set; }
}

public class AgentRunViewModel
{
    public string Mode { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public List<ToolCallSummaryVm> ToolCalls { get; set; } = new();
    public List<DonorDto> MatchedDonors { get; set; } = new();
    public List<CitationVm> Citations { get; set; } = new();
    public bool RequiresConfirmation { get; set; }
}

public class ToolCallSummaryVm
{
    public string ToolName { get; set; } = string.Empty;
    public bool Success { get; set; }
    public bool RequiresConfirmation { get; set; }
    public string Summary { get; set; } = string.Empty;
}

public class CitationVm
{
    public string SourceDocument { get; set; } = string.Empty;
    public string SectionTitle { get; set; } = string.Empty;
    public double Score { get; set; }
    public string Snippet { get; set; } = string.Empty;
}
