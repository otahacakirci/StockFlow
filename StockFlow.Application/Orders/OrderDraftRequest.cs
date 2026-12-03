using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Draft sipariş girdisi; birim fiyat ve toplam taşımaz.
/// </summary>
public sealed record OrderDraftRequest
{
    public OrderType Type { get; init; }

    public int? CustomerId { get; init; }

    public int? SupplierId { get; init; }

    public IReadOnlyList<OrderItemRequest> Items { get; init; } = [];
}
