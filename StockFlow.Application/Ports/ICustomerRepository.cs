using StockFlow.Domain.Entities;

namespace StockFlow.Application.Ports;

/// <summary>Customer yazma use-case'lerinin ve sipariş taraf doğrulamasının veri erişim portu.</summary>
public interface ICustomerRepository : ITrackedChanges
{
    /// <summary>Kaydı izlemeye alarak okur; yoksa <c>null</c> döner.</summary>
    Task<Customer?> FindAsync(int customerId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int customerId, CancellationToken cancellationToken);

    Task<int> CountOrdersAsync(int customerId, CancellationToken cancellationToken);

    Task<bool> HasOrdersAsync(int customerId, CancellationToken cancellationToken);

    void Add(Customer customer);

    void Remove(Customer customer);
}
