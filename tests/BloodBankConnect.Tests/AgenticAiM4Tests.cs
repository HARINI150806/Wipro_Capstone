using System.Net;
using System.Text;
using System.Text.Json;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.McpServer.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace BloodBankConnect.Tests;

public class AgenticAiM4Tests
{
    private static string ResolveKnowledgeBaseDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "docs", "knowledge-base");
            if (Directory.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate docs/knowledge-base directory.");
    }

    [Fact]
    public async Task RagKnowledgeService_QueryCooldownPolicy_ReturnsGroundedCitation()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["KnowledgeBase:Path"] = ResolveKnowledgeBaseDir() })
            .Build();

        var rag = new RagKnowledgeService(config);
        var result = await rag.QueryAsync("What is the 90-day cooldown rule for donors?");

        Assert.NotEmpty(result.Citations);
        Assert.Contains(result.Citations, c => c.SourceDocument == "donor-eligibility-policy.md");
        Assert.Contains("90 days", result.Answer, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BloodBankMcpService_FindEligibleDonors_FiltersAndMinimizesPii()
    {
        var sampleDonors = new List<DonorDto>
        {
            new()
            {
                DonorId = 1, FullName = "Aarav Sharma", Email = "aarav@secret.local",
                Phone = "9876543210", DateOfBirth = new DateTime(1996, 5, 14),
                City = "Chennai", BloodGroupId = 8, BloodGroupCode = "O-", IsEligible = true, CurrentlyEligible = true, Age = 30
            }
        };

        var handler = new StubHttpMessageHandler(req =>
        {
            Assert.Contains("gateway/donors/eligible", req.RequestUri!.ToString());
            Assert.Contains("bloodGroupId=8", req.RequestUri.ToString());
            Assert.Contains("city=Chennai", req.RequestUri.ToString());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(sampleDonors), Encoding.UTF8, "application/json")
            };
        });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient("GatewayClient"))
            .Returns(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5200/") });

        var ragMock = new Mock<IRagKnowledgeService>();
        var mcp = new BloodBankMcpService(factoryMock.Object, ragMock.Object);

        var donors = await mcp.FindEligibleDonorsAsync("O-", "Chennai");

        Assert.Single(donors);
        Assert.Equal("Aarav Sharma", donors[0].FullName);
        // Responsible AI PII minimization: email & DOB must not be forwarded to agent context
        Assert.Equal(string.Empty, donors[0].Email);
        Assert.Equal(default, donors[0].DateOfBirth);
    }

    [Fact]
    public async Task BloodBankMcpService_CreateRequestWithoutConfirmation_RequiresUserConfirmation()
    {
        var factoryMock = new Mock<IHttpClientFactory>();
        var ragMock = new Mock<IRagKnowledgeService>();
        var mcp = new BloodBankMcpService(factoryMock.Object, ragMock.Object);

        using var args = JsonDocument.Parse("{\"hospitalId\":1,\"bloodGroup\":\"O-\",\"unitsRequired\":2,\"confirmed\":false}");
        var result = await mcp.CallToolAsync("create_urgent_blood_request", args.RootElement);

        Assert.False(result.Success);
        Assert.True(result.RequiresConfirmation);
        factoryMock.Verify(f => f.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task FoundryAgentService_FindEligibleDonorsPrompt_CompletesTaskEndToEndViaMcpTools()
    {
        var sampleDonors = new List<DonorDto>
        {
            new() { DonorId = 1, FullName = "Aarav Sharma", Phone = "9876543210", City = "Chennai", BloodGroupId = 8, BloodGroupCode = "O-", Age = 30 }
        };
        var sampleStock = new List<BloodGroupStockSummaryDto>
        {
            new() { BloodGroupId = 8, GroupCode = "O-", AvailableUnits = 3, ExpiringSoonUnits = 1 }
        };

        var handler = new StubHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            var payload = url.Contains("donors/eligible")
                ? JsonSerializer.Serialize(sampleDonors)
                : JsonSerializer.Serialize(sampleStock);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient("GatewayClient"))
            .Returns(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5200/") });

        var ragMock = new Mock<IRagKnowledgeService>();
        var mcp = new BloodBankMcpService(factoryMock.Object, ragMock.Object);
        var config = new ConfigurationBuilder().Build();
        var agent = new FoundryAgentService(mcp, factoryMock.Object, config, NullLogger<FoundryAgentService>.Instance);

        var response = await agent.RunAsync(new AgentRunRequest("Find eligible O- donors in Chennai"));

        Assert.Single(response.MatchedDonors);
        Assert.Equal("Aarav Sharma", response.MatchedDonors[0].FullName);
        Assert.Contains(response.ToolCalls, t => t.ToolName == "find_eligible_donors" && t.Success);
        Assert.Contains(response.ToolCalls, t => t.ToolName == "get_blood_stock_summary" && t.Success);
        Assert.False(response.RequiresConfirmation);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }
}
