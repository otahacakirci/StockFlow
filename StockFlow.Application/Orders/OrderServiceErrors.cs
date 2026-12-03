using StockFlow.Application.Common;
using StockFlow.Domain;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş yazma akışlarının beklenen hatalarını kararlı kod, kategori ve güvenli Türkçe mesajla üretir.
/// </summary>
internal static class OrderServiceErrors
{
    public static ServiceError CreatorRequired()
    {
        return new ServiceError(
            ServiceErrorCategory.Validation,
            OrderServiceErrorCodes.CreatorRequired,
            "Siparişi oluşturan kullanıcı bilgisi zorunludur.");
    }

    public static ServiceError UserNotFound()
    {
        return new ServiceError(
            ServiceErrorCategory.NotFound,
            OrderServiceErrorCodes.UserNotFound,
            "Siparişi oluşturan kullanıcı bulunamadı.");
    }

    public static ServiceError OrderNotFound()
    {
        return new ServiceError(
            ServiceErrorCategory.NotFound,
            OrderServiceErrorCodes.OrderNotFound,
            "Sipariş bulunamadı.");
    }

    public static ServiceError OrderNotDraft(string operation)
    {
        return new ServiceError(
            ServiceErrorCategory.BusinessRule,
            OrderServiceErrorCodes.OrderNotDraft,
            operation == "delete"
                ? "Yalnızca taslak siparişler silinebilir."
                : "Bu işlem yalnızca taslak siparişlerde yapılabilir.");
    }

    public static ServiceError DraftHasStockMovements()
    {
        return new ServiceError(
            ServiceErrorCategory.BusinessRule,
            OrderServiceErrorCodes.DraftHasStockMovements,
            "Stok hareketi bulunan sipariş fiziksel olarak silinemez.");
    }

    public static ServiceError ConcurrencyConflict()
    {
        return new ServiceError(
            ServiceErrorCategory.Conflict,
            OrderServiceErrorCodes.ConcurrencyConflict,
            "Sipariş siz işlem yaparken başka bir işlemle değişti. Güncel bilgileri kontrol edip yeniden deneyin.");
    }

    /// <summary>
    /// Onayda uygulanamayan kalemi ürün adı, SKU, istenen ve mevcut miktarla anlatan <c>BusinessRule</c> hatasına
    /// çevirir: yetersiz stok <c>stock.insufficient</c>, stok aralığı taşması <c>stock.quantity_out_of_range</c> (FR-STOCK-04).
    /// </summary>
    public static ServiceError FromStockViolation(OrderStockViolation violation)
    {
        var outOfRange = violation.Rule == DomainRule.ProductStockOutOfRange;
        var product = violation.Item.Product;
        var reason = outOfRange
            ? "onay, stok miktarını desteklenen aralığın dışına çıkarıyor"
            : "yeterli stok bulunmuyor";

        return new ServiceError(
            ServiceErrorCategory.BusinessRule,
            outOfRange ? OrderServiceErrorCodes.StockQuantityOutOfRange : OrderServiceErrorCodes.InsufficientStock,
            $"{product.Name} (SKU: {product.Sku}) için {reason}: istenen {violation.Item.Quantity}, mevcut {product.StockQuantity}.");
    }
}
