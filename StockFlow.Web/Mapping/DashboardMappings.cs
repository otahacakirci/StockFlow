using StockFlow.Application.Dashboard;
using StockFlow.Web.ViewModels.Dashboard;

namespace StockFlow.Web.Mapping;

/// <summary>
/// Dashboard ekran modeli ile Application DTO'ları arasındaki elle eşleme.
/// </summary>
internal static class DashboardMappings
{
    internal static DashboardRecentOrderViewModel ToViewModel(this DashboardRecentOrderResponse response)
    {
        return new DashboardRecentOrderViewModel(
            response.Id,
            response.OrderNumber,
            response.Type,
            response.Status,
            response.OrderDateUtc,
            response.TotalAmount,
            response.PartyName);
    }

    internal static DashboardViewModel ToViewModel(this DashboardResponse response)
    {
        return new DashboardViewModel(
            response.TotalProductCount,
            response.LowStockProductCount,
            response.TotalCustomerCount,
            response.TotalSupplierCount,
            response.TotalOrderCount,
            response.ConfirmedSaleTotalAmount,
            response.RecentOrders.Select(ToViewModel).ToList());
    }
}
