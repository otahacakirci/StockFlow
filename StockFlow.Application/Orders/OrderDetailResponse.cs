using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Taraf, kalemler ve satır sürümü token'ıyla (DEC-019) sipariş detayı.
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
    IReadOnlyList<OrderItemResponse> Items,
    string RowVersion);
