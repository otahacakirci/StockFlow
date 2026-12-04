using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Dashboard;
using StockFlow.Application.Security;
using StockFlow.Domain.Entities;
using StockFlow.Web.Controllers;
using StockFlow.Web.Models;
using StockFlow.Web.ViewModels.Dashboard;

namespace StockFlow.Tests.Controllers;

public sealed class HomeControllerTests
{
    [Fact]
    public async Task Index_WhenDashboardSucceeds_ReturnsViewModelAndForwardsCancellationToken()
    {
        var dashboard = CreateDashboard();
        var service = new StubDashboardService(dashboard);
        using var cancellationTokenSource = new CancellationTokenSource();
        var controller = CreateController(service);

        var actionResult = await controller.Index(cancellationTokenSource.Token);

        var viewResult = Assert.IsType<ViewResult>(actionResult);
        Assert.Null(viewResult.ViewName);
        ViewModelAssert.Mapped(dashboard, viewResult.Model);
        Assert.Equal(cancellationTokenSource.Token, service.ReceivedCancellationToken);
    }

    [Fact]
    public void Error_ReturnsViewModelWithRequestTraceIdentifier()
    {
        var httpContext = new DefaultHttpContext
        {
            TraceIdentifier = "dashboard-trace"
        };
        var controller = CreateController(new StubDashboardService(CreateDashboard()), httpContext);

        var actionResult = controller.Error();

        var viewResult = Assert.IsType<ViewResult>(actionResult);
        var errorModel = Assert.IsType<ErrorViewModel>(viewResult.Model);
        Assert.Equal(httpContext.TraceIdentifier, errorModel.RequestId);
    }

    [Fact]
    public void Index_RequiresExactlyAdminOrEmployeeRole()
    {
        var indexMethod = typeof(HomeController).GetMethod(nameof(HomeController.Index));

        Assert.NotNull(indexMethod);
        var authorizeAttribute = Assert.Single(
            indexMethod.GetCustomAttributes<AuthorizeAttribute>());
        Assert.NotNull(authorizeAttribute.Roles);
        var roles = authorizeAttribute.Roles.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Assert.Equal([AppRoles.Admin, AppRoles.Employee], roles);
    }

    private static HomeController CreateController(
        IDashboardService dashboardService,
        HttpContext? httpContext = null)
    {
        return new HomeController(dashboardService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext ?? new DefaultHttpContext()
            }
        };
    }

    private static DashboardResponse CreateDashboard()
    {
        return new DashboardResponse(
            12,
            2,
            5,
            3,
            8,
            1250m,
            [
                new DashboardRecentOrderResponse(
                    17,
                    "ORD-17",
                    OrderType.Sale,
                    OrderStatus.Confirmed,
                    new DateTimeOffset(2026, 8, 31, 9, 30, 0, TimeSpan.Zero),
                    1250m,
                    "Test Customer")
            ]);
    }

    private sealed class StubDashboardService(
        DashboardResponse result) : IDashboardService
    {
        public CancellationToken ReceivedCancellationToken { get; private set; }

        public Task<DashboardResponse> GetAsync(
            CancellationToken cancellationToken = default)
        {
            ReceivedCancellationToken = cancellationToken;
            return Task.FromResult(result);
        }
    }
}
