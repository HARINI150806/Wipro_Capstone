using System.Text;
using BloodBankConnect.Contracts.Cloud;
using BloodBankConnect.Contracts.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.AddBloodBankCloudConfigAndSecrets();

var ocelotFile = builder.Environment.IsEnvironment("Docker") ? "ocelot.Docker.json" : "ocelot.json";
builder.Configuration.AddJsonFile(ocelotFile, optional: false, reloadOnChange: true);

var jwtSettings = JwtConfigurationHelper.ReadJwtSettings(builder.Configuration);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer("Bearer", options =>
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

builder.Services.AddOcelot(builder.Configuration);

var app = builder.Build();

app.UseBloodBankAppConfiguration();
app.UseSecurityHeaders();
app.Map("/health", branch =>
{
    branch.Run(async ctx =>
    {
        await ctx.Response.WriteAsJsonAsync(new { service = "BloodBankConnect.Gateway", status = "Healthy" });
    });
});
await app.UseOcelot();

app.Run();
