namespace StockFlow.Application.Products;

/// <summary>
/// Ürün güncelleme girdisi; mevcut stok bu yoldan değiştirilemez.
/// </summary>
public sealed record UpdateProductRequest
{
    public string Name { get; init; } = string.Empty;

    public string Sku { get; init; } = string.Empty;

    public decimal Price { get; init; }

    public int MinimumStockQuantity { get; init; }

    public int CategoryId { get; init; }
}
