namespace StockFlow.Domain.Entities;

/// <summary>
/// Sipariş kalemi. Yalnız <see cref="Order"/> tarafından oluşturulur ve değiştirilir; miktar pozitif, birim fiyat
/// ürün fiyatının kalem eklendiği andaki pozitif snapshot'ıdır.
/// </summary>
public class OrderItem
{
    private OrderItem()
    {
    }

    public int Id { get; private set; }

    public int OrderId { get; private set; }

    public Order Order { get; private set; } = null!;

    public int ProductId { get; private set; }

    public Product Product { get; private set; } = null!;

    public int Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    internal static OrderItem Create(Order order, Product product, int quantity, decimal unitPrice)
    {
        EnsureQuantity(quantity);
        if (!MonetaryAmount.IsValidPositive(unitPrice))
        {
            throw new DomainRuleViolationException(
                DomainRule.OrderItemPriceInvalid,
                "Sipariş kaleminin birim fiyatı pozitif ve saklanabilir aralıkta olmalıdır.");
        }

        return new OrderItem
        {
            Order = order,
            OrderId = order.Id,
            Product = product,
            ProductId = product.Id,
            Quantity = quantity,
            UnitPrice = unitPrice
        };
    }

    internal void ChangeQuantity(int quantity)
    {
        EnsureQuantity(quantity);
        Quantity = quantity;
    }

    internal static void EnsureQuantity(int quantity)
    {
        if (FindQuantityViolation(quantity) is { } violation)
        {
            throw violation;
        }
    }

    internal static DomainRuleViolationException? FindQuantityViolation(int quantity)
    {
        return quantity > 0
            ? null
            : new DomainRuleViolationException(
                DomainRule.OrderItemQuantityInvalid,
                "Sipariş kaleminin miktarı sıfırdan büyük olmalıdır.");
    }
}
