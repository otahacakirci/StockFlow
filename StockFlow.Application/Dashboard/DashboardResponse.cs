namespace StockFlow.Application.Dashboard;

/// <summary>
/// Dashboard metrikleri ve son siparişler.
/// </summary>
public sealed record DashboardResponse(
    int TotalProductCount,
    int LowStockProductCount,
    int TotalCustomerCount,
    int TotalSupplierCount,
    int TotalOrderCount,
    decimal ConfirmedSaleTotalAmount,
    IReadOnlyList<DashboardRecentOrderResponse> RecentOrders);
