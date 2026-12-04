using Microsoft.AspNetCore.Mvc;
using StockFlow.Web.Models;

namespace StockFlow.Web.ViewComponents;

/// <summary>
/// Liste ekranlarının tek sayfalama çubuğu. Filtre, sıralama ve sayfa boyutu <c>routeValues</c> ile verilir ve
/// sayfa bağlantılarında korunur (FR-QUERY-04); tek sayfalık sonuçta hiçbir şey üretmez.
/// </summary>
public sealed class PaginationViewComponent : ViewComponent
{
    private const string ListAction = "Index";
    private const string PageRouteKey = "Page";

    public IViewComponentResult Invoke(int currentPage, int totalPages, string label, object routeValues)
    {
        if (totalPages <= 1)
        {
            return Content(string.Empty);
        }

        return View(new PaginationViewModel(
            currentPage,
            totalPages,
            label,
            currentPage > 1 ? GetPageUrl(routeValues, currentPage - 1) : null,
            currentPage < totalPages ? GetPageUrl(routeValues, currentPage + 1) : null));
    }

    private string? GetPageUrl(object routeValues, int page)
    {
        var values = new RouteValueDictionary(routeValues)
        {
            [PageRouteKey] = page
        };

        return Url.Action(ListAction, values);
    }
}
