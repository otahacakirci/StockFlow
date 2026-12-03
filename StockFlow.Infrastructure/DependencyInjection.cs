using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Ports;
using StockFlow.Infrastructure.Data;
using StockFlow.Infrastructure.Data.Queries;
using StockFlow.Infrastructure.Data.Repositories;
using StockFlow.Infrastructure.Identity;

namespace StockFlow.Infrastructure;

/// <summary>
/// Application port'larının EF Core implementasyonlarını ve başlangıç seeder'larını kaydeder.
/// <see cref="ApplicationDbContext"/> ve Identity kayıtları composition root'ta yapılır.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddStockFlowPersistence(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ISupplierRepository, SupplierRepository>();

        services.AddScoped<ICategoryQueries, CategoryQueries>();
        services.AddScoped<ICustomerQueries, CustomerQueries>();
        services.AddScoped<IDashboardQueries, DashboardQueries>();
        services.AddScoped<IOrderQueries, OrderQueries>();
        services.AddScoped<IProductQueries, ProductQueries>();
        services.AddScoped<IStockMovementQueries, StockMovementQueries>();
        services.AddScoped<ISupplierQueries, SupplierQueries>();

        services.AddScoped<ITransactionManager, EfTransactionManager>();
        services.AddScoped<IUserDirectory, UserDirectory>();

        services.AddScoped<IdentityDataSeeder>();
        services.AddScoped<DemoDataSeeder>();

        return services;
    }

    /// <summary>
    /// Başlangıç verisini sırayla yükler: önce Identity rol ve kullanıcıları, sonra (kapıları açıksa) demo verisi.
    /// Migration uygulamaz (DEC-003).
    /// </summary>
    public static async Task SeedStockFlowDataAsync(this IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        await using var scope = serviceProvider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentityDataSeeder>().SeedAsync();
        await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
    }
}
