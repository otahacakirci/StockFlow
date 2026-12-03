namespace StockFlow.Application.Categories;

/// <summary>
/// Sayfalanmış kategori listesi ve uygulanan filtreler.
/// </summary>
public sealed record CategoryListResponse(
    IReadOnlyList<CategoryResponse> Items,
    string? SearchTerm,
    CategorySortOrder SortOrder,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
