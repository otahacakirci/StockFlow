namespace StockFlow.Application.Products;

/// <summary>
/// Başlangıç stoğuyla yeni ürün girdisi.
/// </summary>
public sealed record CreateProductRequest
{
    public string Name { get; init; } = string.Empty;

    public string Sku { get; init; } = string.Empty;

    public decimal Price { get; init; }

    public int StockQuantity { get; init; }

    public int MinimumStockQuantity { get; init; }

    public int CategoryId { get; init; }
}
