using System.Text;
using BloodBankConnect.Contracts.Cloud;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.RequestService.Api.Data;
using BloodBankConnect.RequestService.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.AddBloodBankCloudConfigAndSecrets();

var connectionString = builder.Configuration.GetConnectionString("RequestDb")
    ?? "Server=localhost\\SQLEXPRESS;Database=BloodBank_RequestDb;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<RequestDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<IServiceBusEventPublisher, AzureServiceBusPublisher>();
builder.Services.AddScoped<IRequestDomainService, RequestDomainService>();

var inventoryBaseUrl = builder.Configuration["ServiceUrls:InventoryApi"] ?? "http://localhost:5202/";
builder.Services.AddHttpClient<IInventoryAllocationClient, InventoryAllocationClient>(client =>
{
    client.BaseAddress = new Uri(inventoryBaseUrl);
});

var donorBaseUrl = builder.Configuration["ServiceUrls:DonorApi"] ?? "http://localhost:5201/";
builder.Services.AddHttpClient<IDonorAccountClient, DonorAccountClient>(client =>
{
    client.BaseAddress = new Uri(donorBaseUrl);
});

var jwtSettings = JwtConfigurationHelper.ReadJwtSettings(builder.Configuration);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey))
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<RequestDbContext>();
        await db.Database.EnsureCreatedAsync();
        await RequestDbSeeder.SeedAsync(db);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "RequestDb initialization skipped at startup.");
    }
}

app.UseBloodBankAppConfiguration();
app.UseSecurityHeaders();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { service = "RequestService.Api", status = "Healthy" }));

app.Run();
