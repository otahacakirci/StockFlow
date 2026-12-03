using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Repositories;

internal sealed class CustomerRepository(ApplicationDbContext dbContext)
    : TrackedRepository(dbContext), ICustomerRepository
{
    public Task<Customer?> FindAsync(int customerId, CancellationToken cancellationToken)
    {
        return DbContext.Customers
            .SingleOrDefaultAsync(customer => customer.Id == customerId, cancellationToken);
    }

    public Task<bool> ExistsAsync(int customerId, CancellationToken cancellationToken)
    {
        return DbContext.Customers.AnyAsync(customer => customer.Id == customerId, cancellationToken);
    }

    public Task<int> CountOrdersAsync(int customerId, CancellationToken cancellationToken)
    {
        return DbContext.Orders.CountAsync(order => order.CustomerId == customerId, cancellationToken);
    }

    public Task<bool> HasOrdersAsync(int customerId, CancellationToken cancellationToken)
    {
        return DbContext.Orders.AnyAsync(order => order.CustomerId == customerId, cancellationToken);
    }

    public void Add(Customer customer)
    {
        DbContext.Customers.Add(customer);
    }

    public void Remove(Customer customer)
    {
        DbContext.Customers.Remove(customer);
    }
}
