using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Dashboard;
using StockFlow.Application.Security;
using StockFlow.Web.Mapping;
using StockFlow.Web.Models;

namespace StockFlow.Web.Controllers;

public sealed class HomeController(IDashboardService dashboardService) : Controller
{
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Employee)]
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var dashboard = await dashboardService.GetAsync(cancellationToken);

        return View(dashboard.ToViewModel());
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [AllowAnonymous]
    public IActionResult Error()
    {
        return View(ErrorViewModel.For(HttpContext));
    }
}
