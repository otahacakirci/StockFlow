using StockFlow.Application.Common;
using StockFlow.Application.Suppliers;

namespace StockFlow.Application.Ports;

/// <summary>Normalize edilmiş tedarikçi listesi ölçütleri.</summary>
public sealed record SupplierListCriteria(
    string? SearchTerm,
    SupplierSortOrder SortOrder,
    NormalizedPageRequest PageRequest);

/// <summary>Salt-okunur tedarikçi sorgu portu.</summary>
public interface ISupplierQueries
{
    Task<PagedItems<SupplierResponse>> ListAsync(SupplierListCriteria criteria, CancellationToken cancellationToken);

    Task<SupplierResponse?> FindAsync(int supplierId, CancellationToken cancellationToken);

    /// <summary>Bütün seçenekleri ada göre sıralı döndürür.</summary>
    Task<IReadOnlyList<SupplierSelectionOptionResponse>> ListSelectionOptionsAsync(CancellationToken cancellationToken);
}
