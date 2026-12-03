using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Repositories;

internal sealed class CategoryRepository(ApplicationDbContext dbContext)
    : TrackedRepository(dbContext), ICategoryRepository
{
    public Task<Category?> FindAsync(int categoryId, CancellationToken cancellationToken)
    {
        return DbContext.Categories
            .SingleOrDefaultAsync(category => category.Id == categoryId, cancellationToken);
    }

    public Task<string?> FindNameAsync(int categoryId, CancellationToken cancellationToken)
    {
        return DbContext.Categories
            .AsNoTracking()
            .Where(category => category.Id == categoryId)
            .Select(category => (string?)category.Name)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<int> CountProductsAsync(int categoryId, CancellationToken cancellationToken)
    {
        return DbContext.Products.CountAsync(product => product.CategoryId == categoryId, cancellationToken);
    }

    public Task<bool> HasProductsAsync(int categoryId, CancellationToken cancellationToken)
    {
        return DbContext.Products.AnyAsync(product => product.CategoryId == categoryId, cancellationToken);
    }

    public void Add(Category category)
    {
        DbContext.Categories.Add(category);
    }

    public void Remove(Category category)
    {
        DbContext.Categories.Remove(category);
    }
}
