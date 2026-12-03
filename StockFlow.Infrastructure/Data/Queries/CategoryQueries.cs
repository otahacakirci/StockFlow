using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Categories;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;

namespace StockFlow.Infrastructure.Data.Queries;

internal sealed class CategoryQueries(ApplicationDbContext dbContext) : ICategoryQueries
{
    public async Task<PagedItems<CategoryResponse>> ListAsync(
        CategoryListCriteria criteria,
        CancellationToken cancellationToken)
    {
        var categories = dbContext.Categories.AsNoTracking();

        if (criteria.SearchTerm is not null)
        {
            categories = categories.Where(category =>
                category.Name.Contains(criteria.SearchTerm));
        }

        var totalCount = await categories.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(criteria.PageRequest, totalCount);

        var orderedCategories = criteria.SortOrder == CategorySortOrder.NameDescending
            ? categories.OrderByDescending(category => category.Name).ThenByDescending(category => category.Id)
            : categories.OrderBy(category => category.Name).ThenBy(category => category.Id);

        var items = await orderedCategories
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(category => new CategoryResponse(
                category.Id,
                category.Name,
                category.Products.Count))
            .ToListAsync(cancellationToken);

        return new PagedItems<CategoryResponse>(items, page.Page, page.PageSize, totalCount, page.TotalPages);
    }

    public Task<CategoryResponse?> FindAsync(int categoryId, CancellationToken cancellationToken)
    {
        return dbContext.Categories
            .AsNoTracking()
            .Where(category => category.Id == categoryId)
            .Select(category => new CategoryResponse(
                category.Id,
                category.Name,
                category.Products.Count))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CategorySelectionOptionResponse>> ListSelectionOptionsAsync(
        CancellationToken cancellationToken)
    {
        return await dbContext.Categories
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .ThenBy(category => category.Id)
            .Select(category => new CategorySelectionOptionResponse(
                category.Id,
                category.Name))
            .ToListAsync(cancellationToken);
    }
}
