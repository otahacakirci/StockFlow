using StockFlow.Domain.Entities;

namespace StockFlow.Application.Ports;

/// <summary>Supplier yazma use-case'lerinin ve sipariş taraf doğrulamasının veri erişim portu.</summary>
public interface ISupplierRepository : ITrackedChanges
{
    /// <summary>Kaydı izlemeye alarak okur; yoksa <c>null</c> döner.</summary>
    Task<Supplier?> FindAsync(int supplierId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int supplierId, CancellationToken cancellationToken);

    Task<int> CountOrdersAsync(int supplierId, CancellationToken cancellationToken);

    Task<bool> HasOrdersAsync(int supplierId, CancellationToken cancellationToken);

    void Add(Supplier supplier);

    void Remove(Supplier supplier);
}
