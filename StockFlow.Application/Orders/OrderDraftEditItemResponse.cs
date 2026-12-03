namespace StockFlow.Application.Orders;

/// <summary>
/// Draft düzenleme ekranının mevcut kalem verisi.
/// </summary>
public sealed record OrderDraftEditItemResponse(
    int ProductId,
    string ProductName,
    string ProductSku,
    int Quantity,
    decimal UnitPrice);
