using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.StockMovements;

/// <summary>
/// Hareket türlerinin Türkçe UI etiketlerini (docs/GLOSSARY.md §2), rozet sınıflarını ve filtre sırasını tek yerde tutar.
/// </summary>
public static class StockMovementTypeDisplay
{
    /// <summary>
    /// Filtre listesinde gösterilecek türler; açılış, sipariş, düzeltme, iade ve transfer sırasıyla.
    /// </summary>
    public static IReadOnlyList<StockMovementType> FilterOrder { get; } =
    [
        StockMovementType.OpeningBalance,
        StockMovementType.PurchaseIn,
        StockMovementType.SaleOut,
        StockMovementType.AdjustmentIn,
        StockMovementType.AdjustmentOut,
        StockMovementType.ReturnIn,
        StockMovementType.ReturnOut,
        StockMovementType.TransferIn,
        StockMovementType.TransferOut
    ];

    public static string GetLabel(StockMovementType type) => type switch
    {
        StockMovementType.OpeningBalance => "Açılış stoğu",
        StockMovementType.PurchaseIn => "Satın alma girişi",
        StockMovementType.SaleOut => "Satış çıkışı",
        StockMovementType.AdjustmentIn => "Düzeltme girişi",
        StockMovementType.AdjustmentOut => "Düzeltme çıkışı",
        StockMovementType.ReturnIn => "İade girişi",
        StockMovementType.ReturnOut => "İade çıkışı",
        StockMovementType.TransferIn => "Transfer girişi",
        StockMovementType.TransferOut => "Transfer çıkışı",
        _ => "Bilinmiyor"
    };

    public static string GetBadgeClass(StockMovementType type)
    {
        if (!Enum.IsDefined(type))
        {
            return "text-bg-secondary";
        }

        if (type == StockMovementType.OpeningBalance)
        {
            return "text-bg-info";
        }

        return type.IsInbound() ? "text-bg-success" : "text-bg-danger";
    }
}
