using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Draft düzenleme ekranının mevcut sipariş verisi ve satır sürümü token'ı (DEC-019).
/// </summary>
public sealed record OrderDraftEditResponse(
    int Id,
    string OrderNumber,
    DateTimeOffset OrderDateUtc,
    OrderType Type,
    int? CustomerId,
    int? SupplierId,
    decimal TotalAmount,
    IReadOnlyList<OrderDraftEditItemResponse> Items,
    string RowVersion);
