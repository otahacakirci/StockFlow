namespace StockFlow.Application.Products;

/// <summary>
/// Sipariş formu için ürün seçeneği.
/// </summary>
public sealed record ProductSelectionOptionResponse(
    int Id,
    string Name,
    string Sku);
