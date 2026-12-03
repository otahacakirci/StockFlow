namespace StockFlow.Application.Categories;

/// <summary>
/// Bağlı ürün sayısıyla kategori çıktısı.
/// </summary>
public sealed record CategoryResponse(
    int Id,
    string Name,
    int ProductCount);
