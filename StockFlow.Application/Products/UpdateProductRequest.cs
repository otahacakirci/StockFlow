namespace StockFlow.Application.Products;

/// <summary>
/// Ürün güncelleme girdisi; mevcut stok bu yoldan değiştirilemez. <see cref="RowVersion"/> formun açıldığı andaki
/// satır sürümüdür (DEC-019).
/// </summary>
public sealed record UpdateProductRequest
{
    public string Name { get; init; } = string.Empty;

    public string Sku { get; init; } = string.Empty;

    public decimal Price { get; init; }

    public int MinimumStockQuantity { get; init; }

    public int CategoryId { get; init; }

    /// <summary>Beklenen satır sürümü (<see cref="Common.RowVersionToken"/>); kalıcı sürümle eşleşmezse <c>Conflict</c>.</summary>
    public string? RowVersion { get; init; }
}
