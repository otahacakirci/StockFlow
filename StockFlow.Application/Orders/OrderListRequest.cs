using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş listesinin arama, filtre, sıralama ve sayfalama isteği.
/// </summary>
public sealed record OrderListRequest
{
    public string? SearchTerm { get; init; }

    public OrderType? Type { get; init; }

    public OrderStatus? Status { get; init; }

    public OrderSortOrder SortOrder { get; init; } = OrderSortOrder.DateDescending;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
