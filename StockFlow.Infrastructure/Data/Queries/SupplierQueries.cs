using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Application.Suppliers;

namespace StockFlow.Infrastructure.Data.Queries;

internal sealed class SupplierQueries(ApplicationDbContext dbContext) : ISupplierQueries
{
    public async Task<PagedItems<SupplierResponse>> ListAsync(
        SupplierListCriteria criteria,
        CancellationToken cancellationToken)
    {
        var suppliers = dbContext.Suppliers.AsNoTracking();

        if (criteria.SearchTerm is not null)
        {
            suppliers = suppliers.Where(supplier =>
                supplier.CompanyName.Contains(criteria.SearchTerm)
                || (supplier.Email != null && supplier.Email.Contains(criteria.SearchTerm))
                || (supplier.Phone != null && supplier.Phone.Contains(criteria.SearchTerm)));
        }

        var totalCount = await suppliers.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(criteria.PageRequest, totalCount);

        var orderedSuppliers = criteria.SortOrder == SupplierSortOrder.CompanyNameDescending
            ? suppliers.OrderByDescending(supplier => supplier.CompanyName).ThenByDescending(supplier => supplier.Id)
            : suppliers.OrderBy(supplier => supplier.CompanyName).ThenBy(supplier => supplier.Id);

        var items = await orderedSuppliers
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(supplier => new SupplierResponse(
                supplier.Id,
                supplier.CompanyName,
                supplier.Email,
                supplier.Phone,
                supplier.Address,
                supplier.Orders.Count))
            .ToListAsync(cancellationToken);

        return new PagedItems<SupplierResponse>(items, page.Page, page.PageSize, totalCount, page.TotalPages);
    }

    public Task<SupplierResponse?> FindAsync(int supplierId, CancellationToken cancellationToken)
    {
        return dbContext.Suppliers
            .AsNoTracking()
            .Where(supplier => supplier.Id == supplierId)
            .Select(supplier => new SupplierResponse(
                supplier.Id,
                supplier.CompanyName,
                supplier.Email,
                supplier.Phone,
                supplier.Address,
                supplier.Orders.Count))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SupplierSelectionOptionResponse>> ListSelectionOptionsAsync(
        CancellationToken cancellationToken)
    {
        return await dbContext.Suppliers
            .AsNoTracking()
            .OrderBy(supplier => supplier.CompanyName)
            .ThenBy(supplier => supplier.Id)
            .Select(supplier => new SupplierSelectionOptionResponse(
                supplier.Id,
                supplier.CompanyName))
            .ToListAsync(cancellationToken);
    }
}
