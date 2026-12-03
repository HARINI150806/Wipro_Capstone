using System.Text;
using BloodBankConnect.Contracts.Cloud;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.DonorService.Api.Data;
using BloodBankConnect.DonorService.Api.Messaging;
using BloodBankConnect.DonorService.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.AddBloodBankCloudConfigAndSecrets();

var connectionString = builder.Configuration.GetConnectionString("DonorDb")
    ?? "Server=localhost\\SQLEXPRESS;Database=BloodBank_DonorDb;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<DonorDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<IDonorDomainService, DonorDomainService>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<ISmsAlertService, SmsAlertService>();
builder.Services.AddHostedService<UrgentRequestConsumerService>();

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
        var db = scope.ServiceProvider.GetRequiredService<DonorDbContext>();
        await db.Database.EnsureCreatedAsync();
        await DonorDbSeeder.SeedAsync(db, builder.Configuration);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "DonorDb initialization skipped at startup.");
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
app.MapGet("/health", () => Results.Ok(new { service = "DonorService.Api", status = "Healthy" }));

app.Run();
