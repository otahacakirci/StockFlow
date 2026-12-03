using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Repositories;

internal sealed class SupplierRepository(ApplicationDbContext dbContext)
    : TrackedRepository(dbContext), ISupplierRepository
{
    public Task<Supplier?> FindAsync(int supplierId, CancellationToken cancellationToken)
    {
        return DbContext.Suppliers
            .SingleOrDefaultAsync(supplier => supplier.Id == supplierId, cancellationToken);
    }

    public Task<bool> ExistsAsync(int supplierId, CancellationToken cancellationToken)
    {
        return DbContext.Suppliers.AnyAsync(supplier => supplier.Id == supplierId, cancellationToken);
    }

    public Task<int> CountOrdersAsync(int supplierId, CancellationToken cancellationToken)
    {
        return DbContext.Orders.CountAsync(order => order.SupplierId == supplierId, cancellationToken);
    }

    public Task<bool> HasOrdersAsync(int supplierId, CancellationToken cancellationToken)
    {
        return DbContext.Orders.AnyAsync(order => order.SupplierId == supplierId, cancellationToken);
    }

    public void Add(Supplier supplier)
    {
        DbContext.Suppliers.Add(supplier);
    }

    public void Remove(Supplier supplier)
    {
        DbContext.Suppliers.Remove(supplier);
    }
}
