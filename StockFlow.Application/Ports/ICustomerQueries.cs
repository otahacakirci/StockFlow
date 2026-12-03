using StockFlow.Application.Common;
using StockFlow.Application.Customers;

namespace StockFlow.Application.Ports;

/// <summary>Normalize edilmiş müşteri listesi ölçütleri.</summary>
public sealed record CustomerListCriteria(
    string? SearchTerm,
    CustomerSortOrder SortOrder,
    NormalizedPageRequest PageRequest);

/// <summary>Salt-okunur müşteri sorgu portu.</summary>
public interface ICustomerQueries
{
    Task<PagedItems<CustomerResponse>> ListAsync(CustomerListCriteria criteria, CancellationToken cancellationToken);

    Task<CustomerResponse?> FindAsync(int customerId, CancellationToken cancellationToken);

    /// <summary>Bütün seçenekleri ada göre sıralı döndürür.</summary>
    Task<IReadOnlyList<CustomerSelectionOptionResponse>> ListSelectionOptionsAsync(CancellationToken cancellationToken);
}
