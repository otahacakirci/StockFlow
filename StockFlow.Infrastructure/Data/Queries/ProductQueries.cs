using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Application.Products;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Queries;

internal sealed class ProductQueries(ApplicationDbContext dbContext) : IProductQueries
{
    public async Task<PagedItems<ProductResponse>> ListAsync(
        ProductListCriteria criteria,
        CancellationToken cancellationToken)
    {
        var products = dbContext.Products.AsNoTracking();

        if (criteria.SearchTerm is not null)
        {
            products = products.Where(product =>
                product.Name.Contains(criteria.SearchTerm)
                || product.Sku.Contains(criteria.SearchTerm));
        }

        if (criteria.CategoryId.HasValue)
        {
            products = products.Where(product =>
                product.CategoryId == criteria.CategoryId.Value);
        }

        if (criteria.LowStockOnly)
        {
            products = products.Where(product =>
                product.StockQuantity <= product.MinimumStockQuantity);
        }

        var totalCount = await products.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(criteria.PageRequest, totalCount);

        var orderedProducts = ApplySort(products, criteria.SortOrder);
        var items = await orderedProducts
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(product => new ProductResponse(
                product.Id,
                product.Name,
                product.Sku,
                product.Price,
                product.StockQuantity,
                product.MinimumStockQuantity,
                product.CategoryId,
                product.Category.Name,
                product.StockQuantity <= product.MinimumStockQuantity,
                !product.OrderItems.Any() && !product.StockMovements.Any(),
                RowVersionToken.Format(product.RowVersion)))
            .ToListAsync(cancellationToken);

        return new PagedItems<ProductResponse>(items, page.Page, page.PageSize, totalCount, page.TotalPages);
    }

    public Task<ProductResponse?> FindAsync(int productId, CancellationToken cancellationToken)
    {
        return dbContext.Products
            .AsNoTracking()
            .Where(product => product.Id == productId)
            .Select(product => new ProductResponse(
                product.Id,
                product.Name,
                product.Sku,
                product.Price,
                product.StockQuantity,
                product.MinimumStockQuantity,
                product.CategoryId,
                product.Category.Name,
                product.StockQuantity <= product.MinimumStockQuantity,
                !product.OrderItems.Any() && !product.StockMovements.Any(),
                RowVersionToken.Format(product.RowVersion)))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductSelectionOptionResponse>> ListSelectionOptionsAsync(
        CancellationToken cancellationToken)
    {
        return await dbContext.Products
            .AsNoTracking()
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Sku)
            .ThenBy(product => product.Id)
            .Select(product => new ProductSelectionOptionResponse(
                product.Id,
                product.Name,
                product.Sku))
            .ToListAsync(cancellationToken);
    }

    private static IOrderedQueryable<Product> ApplySort(
        IQueryable<Product> products,
        ProductSortOrder sortOrder)
    {
        return sortOrder switch
        {
            ProductSortOrder.NameDescending => products
                .OrderByDescending(product => product.Name)
                .ThenByDescending(product => product.Id),
            ProductSortOrder.PriceAscending => products
                .OrderBy(product => product.Price)
                .ThenBy(product => product.Id),
            ProductSortOrder.PriceDescending => products
                .OrderByDescending(product => product.Price)
                .ThenByDescending(product => product.Id),
            ProductSortOrder.StockQuantityAscending => products
                .OrderBy(product => product.StockQuantity)
                .ThenBy(product => product.Id),
            ProductSortOrder.StockQuantityDescending => products
                .OrderByDescending(product => product.StockQuantity)
                .ThenByDescending(product => product.Id),
            _ => products
                .OrderBy(product => product.Name)
                .ThenBy(product => product.Id)
        };
    }
}
