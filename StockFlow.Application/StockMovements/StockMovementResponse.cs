using StockFlow.Domain.Entities;

namespace StockFlow.Application.StockMovements;

/// <summary>
/// Ürün ve sipariş bilgisiyle stok hareketi çıktısı.
/// </summary>
public sealed record StockMovementResponse(
    int Id,
    int ProductId,
    string ProductName,
    string ProductSku,
    int? OrderId,
    string? OrderNumber,
    StockMovementType Type,
    int Quantity,
    string Description,
    DateTimeOffset MovementDateUtc);
