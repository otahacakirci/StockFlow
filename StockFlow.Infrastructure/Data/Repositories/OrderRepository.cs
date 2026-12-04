using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Repositories;

internal sealed class OrderRepository(ApplicationDbContext dbContext)
    : TrackedRepository(dbContext), IOrderRepository
{
    public Task<Order?> LockForUpdateAsync(int orderId, CancellationToken cancellationToken)
    {
        return DbContext.LockOrderForUpdateAsync(orderId, cancellationToken);
    }

    public Task LoadItemsAsync(Order order, CancellationToken cancellationToken)
    {
        return DbContext.Entry(order)
            .Collection(candidate => candidate.Items)
            .LoadAsync(cancellationToken);
    }

    public Task<int> ReserveNextOrderNumberSequenceAsync(
        OrderType type,
        int year,
        CancellationToken cancellationToken)
    {
        return DbContext.ReserveNextOrderNumberSequenceAsync(type, year, cancellationToken);
    }

    public Task<bool> HasStockMovementsAsync(int orderId, CancellationToken cancellationToken)
    {
        return DbContext.StockMovements.AnyAsync(movement => movement.OrderId == orderId, cancellationToken);
    }

    public void Add(Order order)
    {
        DbContext.Orders.Add(order);
    }

    // FK'lar Restrict olduğundan kalemler açıkça silinir; cascade yoktur.
    public void Remove(Order order)
    {
        DbContext.OrderItems.RemoveRange(order.Items);
        DbContext.Orders.Remove(order);
    }

    public void RemoveItem(OrderItem item)
    {
        DbContext.OrderItems.Remove(item);
    }

    // Değeri aynı kalsa da işaretli sütun UPDATE'e girer; SQL Server rowversion'ı ilerletir ve EF satır sürümünü denetler.
    public void MarkUpdated(Order order)
    {
        DbContext.Entry(order).Property(candidate => candidate.TotalAmount).IsModified = true;
    }
}
