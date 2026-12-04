using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace StockFlow.Web.TagHelpers;

/// <summary>
/// Geçerli sayfayı gösteren menü bağlantısına <c>active</c> sınıfını ve <c>aria-current="page"</c> özniteliğini
/// ekler. Eşleşme bağlantının <c>asp-controller</c> değeriyledir; <c>active-nav-match-action</c> verilirse
/// <c>asp-action</c> da eşleşmelidir.
/// </summary>
[HtmlTargetElement("a", Attributes = ActiveNavAttributeName)]
public sealed class ActiveNavTagHelper : TagHelper
{
    private const string ActiveNavAttributeName = "active-nav";

    [HtmlAttributeName(ActiveNavAttributeName)]
    public bool IsNavigationLink { get; set; }

    [HtmlAttributeName("active-nav-match-action")]
    public bool MatchAction { get; set; }

    [HtmlAttributeName("asp-controller")]
    public string? Controller { get; set; }

    [HtmlAttributeName("asp-action")]
    public string? Action { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = default!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!IsNavigationLink
            || !MatchesRoute("controller", Controller)
            || (MatchAction && !MatchesRoute("action", Action)))
        {
            return;
        }

        output.AddClass("active", HtmlEncoder.Default);
        output.Attributes.SetAttribute("aria-current", "page");
    }

    private bool MatchesRoute(string key, string? expected)
    {
        return expected is not null && string.Equals(
            ViewContext.RouteData.Values[key]?.ToString(),
            expected,
            StringComparison.OrdinalIgnoreCase);
    }
}
