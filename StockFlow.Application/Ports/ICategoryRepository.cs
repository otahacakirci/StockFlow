using StockFlow.Domain.Entities;

namespace StockFlow.Application.Ports;

/// <summary>Category yazma use-case'lerinin veri erişim portu.</summary>
public interface ICategoryRepository : ITrackedChanges
{
    /// <summary>Kategoriyi izlemeye alarak okur; yoksa <c>null</c> döner.</summary>
    Task<Category?> FindAsync(int categoryId, CancellationToken cancellationToken);

    Task<string?> FindNameAsync(int categoryId, CancellationToken cancellationToken);

    Task<int> CountProductsAsync(int categoryId, CancellationToken cancellationToken);

    Task<bool> HasProductsAsync(int categoryId, CancellationToken cancellationToken);

    void Add(Category category);

    void Remove(Category category);
}
