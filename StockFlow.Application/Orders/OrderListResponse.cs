using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sayfalanmış sipariş listesi ve uygulanan filtreler.
/// </summary>
public sealed record OrderListResponse(
    IReadOnlyList<OrderListItemResponse> Items,
    string? SearchTerm,
    OrderType? Type,
    OrderStatus? Status,
    OrderSortOrder SortOrder,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
