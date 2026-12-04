using StockFlow.Domain.Entities;

namespace StockFlow.Application.Ports;

/// <summary>
/// Sipariş aggregate'inin yazma portu. Kilit gerektiren işlemler açık transaction ister (DEC-008, DEC-016);
/// <see cref="ITrackedChanges.SaveChangesAsync"/> onayda aynı transaction'da kilitlenen ürünlerin stoklarını ve
/// <see cref="Order.Confirm"/>'un eklediği stok hareketlerini de yazar.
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

    /// <summary>
    /// <see cref="Order.ReplaceItems"/> ile çıkarılan kalemi silinmek üzere işaretler; FK'lar Restrict olduğundan
    /// kalem silmesi cascade ile değil açıkça yapılır.
    /// </summary>
    void RemoveItem(OrderItem item);

    /// <summary>
    /// Siparişin satırını, yalnız kalemleri değişmiş olsa bile güncellenmiş sayar; kayıtta <c>RowVersion</c> ilerler ve
    /// önceki sürümü taşıyan formlar bayat kalır (DEC-019).
    /// </summary>
    void MarkUpdated(Order order);
}
