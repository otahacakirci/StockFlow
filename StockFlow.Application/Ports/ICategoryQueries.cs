using StockFlow.Application.Common;
using StockFlow.Application.Categories;

namespace StockFlow.Application.Ports;

/// <summary>Normalize edilmiş kategori listesi ölçütleri.</summary>
public sealed record CategoryListCriteria(
    string? SearchTerm,
    CategorySortOrder SortOrder,
    NormalizedPageRequest PageRequest);

/// <summary>Salt-okunur kategori sorgu portu.</summary>
public interface ICategoryQueries
{
    Task<PagedItems<CategoryResponse>> ListAsync(CategoryListCriteria criteria, CancellationToken cancellationToken);

    Task<CategoryResponse?> FindAsync(int categoryId, CancellationToken cancellationToken);

    /// <summary>Bütün seçenekleri ada göre sıralı döndürür.</summary>
    Task<IReadOnlyList<CategorySelectionOptionResponse>> ListSelectionOptionsAsync(CancellationToken cancellationToken);
}
