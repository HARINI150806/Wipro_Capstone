using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BloodBankConnect.Web.TagHelpers;

/// <summary>
/// Custom Tag Helper rendering a Bootstrap status badge for blood stock availability levels.
/// Usage: &lt;blood-stock-badge available-units="5"&gt;&lt;/blood-stock-badge&gt;
/// </summary>
[HtmlTargetElement("blood-stock-badge")]
public class BloodStockBadgeTagHelper : TagHelper
{
    [HtmlAttributeName("available-units")]
    public int AvailableUnits { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";

        var (cssClass, label) = AvailableUnits switch
        {
            <= 0 => ("badge bg-danger", "Out of Stock"),
            <= 2 => ("badge bg-warning text-dark", "Critical Low"),
            <= 5 => ("badge bg-info text-dark", "Moderate"),
            _ => ("badge bg-success", "Adequate")
        };

        output.Attributes.SetAttribute("class", cssClass);
        output.Content.SetContent($"{label} ({AvailableUnits})");
    }
}
