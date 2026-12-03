namespace StockFlow.Domain.Entities;

/// <summary>
/// Hareket türünden stok yönünü ve sipariş bağı zorunluluğunu okuyan tek C# kaynağıdır (DEC-014).
/// Veritabanındaki <c>CK_StockMovements_OrderReference_MatchesType</c> kısıtı aynı eşlemeyi uygular.
/// </summary>
public static class StockMovementTypeExtensions
{
    /// <summary>
    /// Hareketin stoğu artırıp artırmadığını döndürür; tanımsız türde <see cref="ArgumentOutOfRangeException"/> fırlatır.
    /// </summary>
    public static bool IsInbound(this StockMovementType type)
    {
        return type switch
        {
            StockMovementType.PurchaseIn
                or StockMovementType.OpeningBalance
                or StockMovementType.AdjustmentIn
                or StockMovementType.ReturnIn
                or StockMovementType.TransferIn => true,
            StockMovementType.SaleOut
                or StockMovementType.AdjustmentOut
                or StockMovementType.ReturnOut
                or StockMovementType.TransferOut => false,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };
    }

    /// <summary>
    /// Hareketin bir siparişe bağlı olmak zorunda olup olmadığını döndürür; tanımsız türde <see cref="ArgumentOutOfRangeException"/> fırlatır.
    /// Alış, satış ve iade hareketleri siparişe bağlıdır; açılış, düzeltme ve transfer hareketleri siparişsizdir.
    /// </summary>
    public static bool RequiresOrder(this StockMovementType type)
    {
        return type switch
        {
            StockMovementType.PurchaseIn
                or StockMovementType.SaleOut
                or StockMovementType.ReturnIn
                or StockMovementType.ReturnOut => true,
            StockMovementType.OpeningBalance
                or StockMovementType.AdjustmentIn
                or StockMovementType.AdjustmentOut
                or StockMovementType.TransferIn
                or StockMovementType.TransferOut => false,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };
    }

    /// <summary>
    /// Hareketin stok üzerindeki işaretli etkisini döndürür (giriş pozitif, çıkış negatif).
    /// </summary>
    public static int SignedQuantity(this StockMovementType type, int quantity)
    {
        return type.IsInbound() ? quantity : -quantity;
    }
}
