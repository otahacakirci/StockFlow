using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Categories;
using StockFlow.Application.Customers;
using StockFlow.Application.Dashboard;
using StockFlow.Application.Orders;
using StockFlow.Application.Products;
using StockFlow.Application.StockMovements;
using StockFlow.Application.Suppliers;

namespace StockFlow.Application;

/// <summary>
/// Uygulama Service'lerinin kayıtlarını toplar; veri erişim ve transaction port'ları Infrastructure'dan gelir.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddStockFlowApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<OrderDraftValidator>();
        services.AddScoped<OrderTransactionBoundary>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IOrderQueryService, OrderQueryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IStockMovementQueryService, StockMovementQueryService>();
        services.AddScoped<ISupplierService, SupplierService>();

        return services;
    }
}
