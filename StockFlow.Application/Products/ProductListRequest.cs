namespace StockFlow.Application.Products;

/// <summary>
/// Ürün listesinin arama, filtre, sıralama ve sayfalama isteği.
/// </summary>
public sealed record ProductListRequest
{
    public string? SearchTerm { get; init; }

    public int? CategoryId { get; init; }

    public bool LowStockOnly { get; init; }

    public ProductSortOrder SortOrder { get; init; } = ProductSortOrder.NameAscending;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
