using BloodBankConnect.Contracts.Cloud;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.McpServer.Services;

var builder = WebApplication.CreateBuilder(args);

builder.AddBloodBankCloudConfigAndSecrets();

var gatewayBaseUrl = builder.Configuration["ApiGateway:BaseUrl"] ?? "http://localhost:5200/";
builder.Services.AddHttpClient("GatewayClient", client =>
{
    client.BaseAddress = new Uri(gatewayBaseUrl);
});

builder.Services.AddSingleton<IRagKnowledgeService, RagKnowledgeService>();
builder.Services.AddScoped<IBloodBankMcpService, BloodBankMcpService>();
builder.Services.AddScoped<IFoundryAgentService, FoundryAgentService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseBloodBankAppConfiguration();
app.UseSecurityHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { service = "BloodBankConnect.McpServer", status = "Healthy" }));

app.Run();
