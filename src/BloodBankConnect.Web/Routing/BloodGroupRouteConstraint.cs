using System.Text.RegularExpressions;

namespace BloodBankConnect.Web.Routing;

/// <summary>
/// Route constraint that matches standard ABO/Rh blood group codes (e.g., A+, O-, AB+).
/// </summary>
public sealed partial class BloodGroupRouteConstraint : IRouteConstraint
{
    [GeneratedRegex("^(A|B|AB|O)[+-]$", RegexOptions.IgnoreCase)]
    private static partial Regex BloodGroupRegex();

    public bool Match(
        HttpContext? httpContext,
        IRouter? route,
        string routeKey,
        RouteValueDictionary values,
        RouteDirection routeDirection)
    {
        if (!values.TryGetValue(routeKey, out var value) || value is null)
        {
            return false;
        }

        var code = Uri.UnescapeDataString(Convert.ToString(value) ?? string.Empty).Trim();
        return BloodGroupRegex().IsMatch(code);
    }
}
