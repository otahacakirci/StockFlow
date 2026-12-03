using Microsoft.Extensions.Logging;
using StockFlow.Application.Categories;
using StockFlow.Application.Customers;
using StockFlow.Application.Dashboard;
using StockFlow.Application.Orders;
using StockFlow.Application.Products;
using StockFlow.Application.StockMovements;
using StockFlow.Application.Suppliers;
using StockFlow.Infrastructure.Data;
using StockFlow.Infrastructure.Data.Queries;
using StockFlow.Infrastructure.Data.Repositories;
using StockFlow.Infrastructure.Identity;

namespace StockFlow.Tests.Infrastructure;

/// <summary>
/// İlişkisel testler için Application Service'lerini tek bir <see cref="ApplicationDbContext"/> üzerindeki gerçek
/// Infrastructure port implementasyonlarıyla kurar; production'daki istek kapsamıyla aynı paylaşımı sağlar.
/// </summary>
internal static class TestServices
{
    public static CategoryService CreateCategoryService(
        ApplicationDbContext dbContext,
        ILogger<CategoryService> logger)
    {
        return new CategoryService(new CategoryRepository(dbContext), new CategoryQueries(dbContext), logger);
    }

    public static CustomerService CreateCustomerService(
        ApplicationDbContext dbContext,
        ILogger<CustomerService> logger)
    {
        return new CustomerService(new CustomerRepository(dbContext), new CustomerQueries(dbContext), logger);
    }

    public static SupplierService CreateSupplierService(
        ApplicationDbContext dbContext,
        ILogger<SupplierService> logger)
    {
        return new SupplierService(new SupplierRepository(dbContext), new SupplierQueries(dbContext), logger);
    }

    public static ProductService CreateProductService(
        ApplicationDbContext dbContext,
        TimeProvider timeProvider,
        ILogger<ProductService> logger)
    {
        return new ProductService(
            new ProductRepository(dbContext),
            new CategoryRepository(dbContext),
            new ProductQueries(dbContext),
            timeProvider,
            logger);
    }

    public static OrderService CreateOrderService(
        ApplicationDbContext dbContext,
        ILogger<OrderService> logger,
        TimeProvider timeProvider,
        OrderStockConfirmationPlanner stockConfirmationPlanner)
    {
        return new OrderService(
            new OrderRepository(dbContext),
            new ProductRepository(dbContext),
            new CustomerRepository(dbContext),
            new SupplierRepository(dbContext),
            new UserDirectory(dbContext),
            new EfTransactionManager(dbContext),
            logger,
            timeProvider,
            stockConfirmationPlanner);
    }

    public static OrderQueryService CreateOrderQueryService(ApplicationDbContext dbContext)
    {
        return new OrderQueryService(new OrderQueries(dbContext));
    }

    public static StockMovementQueryService CreateStockMovementQueryService(ApplicationDbContext dbContext)
    {
        return new StockMovementQueryService(new StockMovementQueries(dbContext));
    }

    public static DashboardService CreateDashboardService(ApplicationDbContext dbContext)
    {
        return new DashboardService(new DashboardQueries(dbContext));
    }
}
