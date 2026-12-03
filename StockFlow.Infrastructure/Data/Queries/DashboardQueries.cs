using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Dashboard;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Queries;

/// <summary>Dashboard metriklerini ve son siparişleri entity yüklemeden hesaplar.</summary>
internal sealed class DashboardQueries(ApplicationDbContext dbContext) : IDashboardQueries
{
    public async Task<DashboardResponse> GetAsync(int recentOrderCount, CancellationToken cancellationToken)
    {
        var productMetrics = await dbContext.Products
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(products => new ProductMetrics(
                products.Count(),
                products.Count(product =>
                    product.StockQuantity <= product.MinimumStockQuantity)))
            .SingleOrDefaultAsync(cancellationToken);

        var totalCustomerCount = await dbContext.Customers
            .AsNoTracking()
            .CountAsync(cancellationToken);
        var totalSupplierCount = await dbContext.Suppliers
            .AsNoTracking()
            .CountAsync(cancellationToken);

        var orderMetrics = await dbContext.Orders
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(orders => new OrderMetrics(
                orders.Count(),
                orders.Sum(order =>
                    order.Type == OrderType.Sale && order.Status == OrderStatus.Confirmed
                        ? order.TotalAmount
                        : 0m)))
            .SingleOrDefaultAsync(cancellationToken);

        var recentOrders = await dbContext.Orders
            .AsNoTracking()
            .OrderByDescending(order => order.OrderDate)
            .ThenByDescending(order => order.Id)
            .Take(recentOrderCount)
            .Select(order => new DashboardRecentOrderResponse(
                order.Id,
                order.OrderNumber,
                order.Type,
                order.Status,
                UtcDateTimePolicy.FromStorage(order.OrderDate),
                order.TotalAmount,
                order.Type == OrderType.Sale
                    ? order.Customer!.Name
                    : order.Supplier!.CompanyName))
            .ToListAsync(cancellationToken);

        return new DashboardResponse(
            productMetrics?.TotalProductCount ?? 0,
            productMetrics?.LowStockProductCount ?? 0,
            totalCustomerCount,
            totalSupplierCount,
            orderMetrics?.TotalOrderCount ?? 0,
            orderMetrics?.ConfirmedSaleTotalAmount ?? 0m,
            recentOrders);
    }

    private sealed record ProductMetrics(
        int TotalProductCount,
        int LowStockProductCount);

    private sealed record OrderMetrics(
        int TotalOrderCount,
        decimal ConfirmedSaleTotalAmount);
}
