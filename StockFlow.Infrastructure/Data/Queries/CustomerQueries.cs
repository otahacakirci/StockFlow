using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Customers;
using StockFlow.Application.Ports;

namespace StockFlow.Infrastructure.Data.Queries;

internal sealed class CustomerQueries(ApplicationDbContext dbContext) : ICustomerQueries
{
    public async Task<PagedItems<CustomerResponse>> ListAsync(
        CustomerListCriteria criteria,
        CancellationToken cancellationToken)
    {
        var customers = dbContext.Customers.AsNoTracking();

        if (criteria.SearchTerm is not null)
        {
            customers = customers.Where(customer =>
                customer.Name.Contains(criteria.SearchTerm)
                || (customer.Email != null && customer.Email.Contains(criteria.SearchTerm))
                || (customer.Phone != null && customer.Phone.Contains(criteria.SearchTerm)));
        }

        var totalCount = await customers.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(criteria.PageRequest, totalCount);

        var orderedCustomers = criteria.SortOrder == CustomerSortOrder.NameDescending
            ? customers.OrderByDescending(customer => customer.Name).ThenByDescending(customer => customer.Id)
            : customers.OrderBy(customer => customer.Name).ThenBy(customer => customer.Id);

        var items = await orderedCustomers
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(customer => new CustomerResponse(
                customer.Id,
                customer.Name,
                customer.Email,
                customer.Phone,
                customer.Address,
                customer.Orders.Count))
            .ToListAsync(cancellationToken);

        return new PagedItems<CustomerResponse>(items, page.Page, page.PageSize, totalCount, page.TotalPages);
    }

    public Task<CustomerResponse?> FindAsync(int customerId, CancellationToken cancellationToken)
    {
        return dbContext.Customers
            .AsNoTracking()
            .Where(customer => customer.Id == customerId)
            .Select(customer => new CustomerResponse(
                customer.Id,
                customer.Name,
                customer.Email,
                customer.Phone,
                customer.Address,
                customer.Orders.Count))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerSelectionOptionResponse>> ListSelectionOptionsAsync(
        CancellationToken cancellationToken)
    {
        return await dbContext.Customers
            .AsNoTracking()
            .OrderBy(customer => customer.Name)
            .ThenBy(customer => customer.Id)
            .Select(customer => new CustomerSelectionOptionResponse(
                customer.Id,
                customer.Name))
            .ToListAsync(cancellationToken);
    }
}
