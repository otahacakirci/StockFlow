using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Taraf ve kalemleriyle sipariş detayı.
/// </summary>
public sealed record OrderDetailResponse(
    int Id,
    string OrderNumber,
    OrderType Type,
    OrderStatus Status,
    DateTimeOffset OrderDateUtc,
    decimal TotalAmount,
    int? CustomerId,
    string? CustomerName,
    int? SupplierId,
    string? SupplierCompanyName,
    IReadOnlyList<OrderItemResponse> Items);
