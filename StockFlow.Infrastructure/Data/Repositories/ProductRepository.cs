using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Repositories;

internal sealed class ProductRepository(ApplicationDbContext dbContext)
    : TrackedRepository(dbContext), IProductRepository
{
    public Task<Product?> FindAsync(int productId, CancellationToken cancellationToken)
    {
        return DbContext.Products
            .SingleOrDefaultAsync(product => product.Id == productId, cancellationToken);
    }

    public Task<bool> SkuExistsAsync(string sku, int? excludedProductId, CancellationToken cancellationToken)
    {
        return DbContext.Products.AnyAsync(
            product => product.Sku == sku
                && (!excludedProductId.HasValue || product.Id != excludedProductId.Value),
            cancellationToken);
    }

    public Task<bool> HasOrderItemsAsync(int productId, CancellationToken cancellationToken)
    {
        return DbContext.OrderItems.AnyAsync(item => item.ProductId == productId, cancellationToken);
    }

    public Task<bool> HasStockMovementsAsync(int productId, CancellationToken cancellationToken)
    {
        return DbContext.StockMovements.AnyAsync(movement => movement.ProductId == productId, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<int, decimal>> GetPricesAsync(
        IReadOnlyCollection<int> productIds,
        CancellationToken cancellationToken)
    {
        return await DbContext.Products
            .AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .Select(product => new { product.Id, product.Price })
            .ToDictionaryAsync(product => product.Id, product => product.Price, cancellationToken);
    }

    public Task<IReadOnlyList<Product>> LockForUpdateAsync(
        IEnumerable<int> productIds,
        CancellationToken cancellationToken)
    {
        return DbContext.LockProductsForUpdateAsync(productIds, cancellationToken);
    }

    public void Add(Product product)
    {
        DbContext.Products.Add(product);
    }

    public void Remove(Product product)
    {
        DbContext.Products.Remove(product);
    }
}
