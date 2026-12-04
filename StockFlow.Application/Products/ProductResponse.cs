namespace StockFlow.Application.Products;

/// <summary>
/// Kategori adı, düşük stok, silinebilirlik ve satır sürümü token'ıyla (DEC-019) ürün çıktısı.
/// </summary>
public sealed record ProductResponse(
    int Id,
    string Name,
    string Sku,
    decimal Price,
    int StockQuantity,
    int MinimumStockQuantity,
    int CategoryId,
    string CategoryName,
    bool IsLowStock,
    bool CanDelete,
    string RowVersion);
