namespace StockFlow.Application.Customers;

/// <summary>
/// Sayfalanmış müşteri listesi ve uygulanan filtreler.
/// </summary>
public sealed record CustomerListResponse(
    IReadOnlyList<CustomerResponse> Items,
    string? SearchTerm,
    CustomerSortOrder SortOrder,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
