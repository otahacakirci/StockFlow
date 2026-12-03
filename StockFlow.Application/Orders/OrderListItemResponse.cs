using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş listesi satırı.
/// </summary>
public sealed record OrderListItemResponse(
    int Id,
    string OrderNumber,
    OrderType Type,
    OrderStatus Status,
    DateTimeOffset OrderDateUtc,
    decimal TotalAmount,
    string PartyName,
    int ItemCount);
