using System.Text;
using BloodBankConnect.Contracts.Cloud;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.InventoryService.Api.Data;
using BloodBankConnect.InventoryService.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.AddBloodBankCloudConfigAndSecrets();

var connectionString = builder.Configuration.GetConnectionString("InventoryDb")
    ?? "Server=localhost\\SQLEXPRESS;Database=BloodBank_InventoryDb;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<InventoryDbContext>(options => options.UseSqlServer(connectionString));

// Redis Distributed Cache (falls back to in-memory distributed cache if Redis connection is omitted in local dev)
var redisConnection = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnection;
        options.InstanceName = "BloodBankConnect:";
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddScoped<IInventoryDomainService, InventoryDomainService>();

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
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await db.Database.EnsureCreatedAsync();
        await InventoryDbSeeder.SeedAsync(db);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "InventoryDb initialization skipped at startup.");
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
app.MapGet("/health", () => Results.Ok(new { service = "InventoryService.Api", status = "Healthy" }));

app.Run();
