using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BloodBankConnect.Web.Filters;

/// <summary>
/// Custom action filter that logs action execution details, user role from Session/Claims, duration, and exceptions.
/// </summary>
public class AuditLoggingActionFilter : IAsyncActionFilter
{
    private readonly ILogger<AuditLoggingActionFilter> _logger;

    public AuditLoggingActionFilter(ILogger<AuditLoggingActionFilter> logger)
    {
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var controller = context.RouteData.Values["controller"]?.ToString() ?? "Unknown";
        var action = context.RouteData.Values["action"]?.ToString() ?? "Unknown";
        var role = context.HttpContext.Session.GetString("UserRole") ?? "Anonymous";
        var userEmail = context.HttpContext.User.Identity?.Name ?? "Guest";

        var stopwatch = Stopwatch.StartNew();
        _logger.LogInformation(
            "Executing {Controller}.{Action} by User={User} Role={Role}",
            controller,
            action,
            userEmail,
            role);

        var executedContext = await next();
        stopwatch.Stop();

        if (executedContext.Exception is not null && !executedContext.ExceptionHandled)
        {
            _logger.LogError(
                executedContext.Exception,
                "Unhandled exception in {Controller}.{Action} after {ElapsedMs} ms",
                controller,
                action,
                stopwatch.ElapsedMilliseconds);
        }
        else
        {
            _logger.LogInformation(
                "Completed {Controller}.{Action} in {ElapsedMs} ms",
                controller,
                action,
                stopwatch.ElapsedMilliseconds);
        }
    }
}
