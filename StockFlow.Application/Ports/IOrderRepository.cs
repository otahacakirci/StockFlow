using StockFlow.Domain.Entities;

namespace StockFlow.Application.Ports;

/// <summary>
/// Sipariş aggregate'inin yazma portu. Kilit gerektiren işlemler açık transaction ister (DEC-008, DEC-016);
/// <see cref="ITrackedChanges.SaveChangesAsync"/> onayda aynı transaction'da kilitlenen ürünlerin stoklarını da yazar.
/// </summary>
public interface IOrderRepository : ITrackedChanges
{
    /// <summary>Siparişi güncelleme kilidiyle okur ve izlemeye alır; yoksa <c>null</c> döner.</summary>
    Task<Order?> LockForUpdateAsync(int orderId, CancellationToken cancellationToken);

    Task LoadItemsAsync(Order order, CancellationToken cancellationToken);

    /// <summary>Tür ve UTC yıl sayacından sıradaki sipariş numarası sırasını ayırır (DEC-016).</summary>
    Task<int> ReserveNextOrderNumberSequenceAsync(OrderType type, int year, CancellationToken cancellationToken);

    Task<bool> HasStockMovementsAsync(int orderId, CancellationToken cancellationToken);

    void Add(Order order);

    /// <summary>Siparişi yüklenmiş kalemleriyle birlikte silinmek üzere işaretler.</summary>
    void Remove(Order order);

    void RemoveItem(OrderItem item);

    void AddStockMovement(StockMovement movement);
}
