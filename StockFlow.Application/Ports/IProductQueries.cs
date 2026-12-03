using StockFlow.Application.Common;
using StockFlow.Application.Products;

namespace StockFlow.Application.Ports;

/// <summary>Normalize edilmiş ürün listesi ölçütleri.</summary>
public sealed record ProductListCriteria(
    string? SearchTerm,
    int? CategoryId,
    bool LowStockOnly,
    ProductSortOrder SortOrder,
    NormalizedPageRequest PageRequest);

/// <summary>Salt-okunur ürün sorgu portu.</summary>
public interface IProductQueries
{
    Task<PagedItems<ProductResponse>> ListAsync(ProductListCriteria criteria, CancellationToken cancellationToken);

    Task<ProductResponse?> FindAsync(int productId, CancellationToken cancellationToken);

    /// <summary>Bütün seçenekleri ad ve SKU'ya göre sıralı döndürür.</summary>
    Task<IReadOnlyList<ProductSelectionOptionResponse>> ListSelectionOptionsAsync(CancellationToken cancellationToken);
}
