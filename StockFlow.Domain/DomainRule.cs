namespace StockFlow.Domain;

/// <summary>
/// Domain entity'lerinin koruduğu değişmez ve durum geçişi kurallarının kararlı kimlikleri (DEC-018). Değerler kalıcı
/// değildir; testler ve loglar ihlal edilen kuralı bu kimlikle ayırt eder.
/// </summary>
public enum DomainRule
{
    ValueRequired,
    ValueTooLong,
    ValueOutOfRange,
    OrderNotDraft,
    OrderPartyInvalid,
    OrderItemsRequired,
    OrderDuplicateProduct,
    OrderItemQuantityInvalid,
    OrderItemPriceInvalid,
    OrderItemProductMissing,
    OrderTotalOutOfRange,
    ProductPriceInvalid,
    ProductStockInsufficient,
    ProductStockOutOfRange,
    StockMovementQuantityInvalid,
    StockMovementOrderMismatch
}
