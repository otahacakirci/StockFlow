namespace StockFlow.Application.Suppliers;

/// <summary>
/// Sayfalanmış tedarikçi listesi ve uygulanan filtreler.
/// </summary>
public sealed record SupplierListResponse(
    IReadOnlyList<SupplierResponse> Items,
    string? SearchTerm,
    SupplierSortOrder SortOrder,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
