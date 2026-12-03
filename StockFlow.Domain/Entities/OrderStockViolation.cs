namespace StockFlow.Domain.Entities;

/// <summary>
/// Onayda stok hareketi uygulanamayacak bir kalem ve ihlal edilen kural: Sale'de
/// <see cref="DomainRule.ProductStockInsufficient"/>, Purchase'ta <see cref="DomainRule.ProductStockOutOfRange"/>.
/// İstenen miktar <see cref="OrderItem.Quantity"/>, mevcut stok kalem ürününün <see cref="Product.StockQuantity"/>
/// değeridir.
/// </summary>
public readonly record struct OrderStockViolation(OrderItem Item, DomainRule Rule);
