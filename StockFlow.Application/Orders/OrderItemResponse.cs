namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş detayındaki kalem çıktısı.
/// </summary>
public sealed record OrderItemResponse(
    int Id,
    int ProductId,
    string ProductName,
    string ProductSku,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);
