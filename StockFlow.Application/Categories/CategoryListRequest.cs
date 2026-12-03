namespace StockFlow.Application.Categories;

/// <summary>
/// Kategori listesinin arama, sıralama ve sayfalama isteği.
/// </summary>
public sealed record CategoryListRequest
{
    public string? SearchTerm { get; init; }

    public CategorySortOrder SortOrder { get; init; } = CategorySortOrder.NameAscending;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
