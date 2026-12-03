namespace StockFlow.Application.Orders;

/// <summary>
/// Draft sipariş kalemi girdisi.
/// </summary>
public sealed record OrderItemRequest
{
    public int ProductId { get; init; }

    public int Quantity { get; init; }
}
