using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BloodBankConnect.Contracts.Security;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Hospital = "Hospital";
    public const string Donor = "Donor";
}

public class JwtSettings
{
    public string Issuer { get; set; } = "BloodBankConnect";
    public string Audience { get; set; } = "BloodBankConnect.Clients";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 120;
}

/// <summary>
/// Middleware enforcing security response headers across all APIs, Gateway, and MVC UI.
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
        context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
        context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
        context.Response.Headers.TryAdd("X-XSS-Protection", "0");
        context.Response.Headers.TryAdd(
            "Content-Security-Policy",
            "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:;");

        await _next(context);
    }
}

public static class SecurityApplicationBuilderExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.UseMiddleware<SecurityHeadersMiddleware>();
}

public static class OutputEncodingHelper
{
    public static string EncodeForHtml(string? input) =>
        string.IsNullOrEmpty(input) ? string.Empty : HtmlEncoder.Default.Encode(input);
}

public static class JwtConfigurationHelper
{
    public static JwtSettings ReadJwtSettings(IConfiguration configuration)
    {
        var settings = configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
        if (string.IsNullOrWhiteSpace(settings.SigningKey) || settings.SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey must be configured (at least 32 characters) via environment variables, user-secrets, or Key Vault.");
        }

        return settings;
    }
}
