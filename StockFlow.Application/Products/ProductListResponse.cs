namespace StockFlow.Application.Products;

/// <summary>
/// Sayfalanmış ürün listesi ve uygulanan filtreler.
/// </summary>
public sealed record ProductListResponse(
    IReadOnlyList<ProductResponse> Items,
    string? SearchTerm,
    int? CategoryId,
    bool LowStockOnly,
    ProductSortOrder SortOrder,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
