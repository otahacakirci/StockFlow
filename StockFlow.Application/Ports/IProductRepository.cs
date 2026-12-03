using StockFlow.Domain.Entities;

namespace StockFlow.Application.Ports;

/// <summary>Product yazma use-case'lerinin ve sipariş akışının ürün veri erişim portu.</summary>
public interface IProductRepository : ITrackedChanges
{
    /// <summary>Ürünü izlemeye alarak okur; yoksa <c>null</c> döner.</summary>
    Task<Product?> FindAsync(int productId, CancellationToken cancellationToken);

    Task<bool> SkuExistsAsync(string sku, int? excludedProductId, CancellationToken cancellationToken);

    Task<bool> HasOrderItemsAsync(int productId, CancellationToken cancellationToken);

    Task<bool> HasStockMovementsAsync(int productId, CancellationToken cancellationToken);

    /// <summary>
    /// Var olan ürünleri kilitsiz okuyup izlemeye alır; bulunamayanlar sonuçta yer almaz. Draft kalemlerinin fiyat
    /// snapshot'ı için kullanılır; onayda ürünler <see cref="LockForUpdateAsync"/> ile okunur.
    /// </summary>
    Task<IReadOnlyList<Product>> FindManyAsync(
        IReadOnlyCollection<int> productIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// Ürünleri açık transaction içinde artan <c>Id</c> sırasıyla güncelleme kilidiyle okur ve izlemeye alır; önceden
    /// izlenen ürün kilit sonrası yeniden yüklenir (DEC-008). Bulunamayan ürünler sonuçta yer almaz.
    /// </summary>
    Task<IReadOnlyList<Product>> LockForUpdateAsync(
        IEnumerable<int> productIds,
        CancellationToken cancellationToken);

    /// <summary>Ürünü, varsa birlikte eklenen açılış hareketiyle kaydedilmek üzere izlemeye alır.</summary>
    void Add(Product product);

    void Remove(Product product);
}
