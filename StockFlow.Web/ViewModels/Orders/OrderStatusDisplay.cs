using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Orders;

/// <summary>
/// Sipariş durumunun Türkçe UI etiketini (docs/GLOSSARY.md §2) ve rozet sınıfını tek yerde tutar.
/// </summary>
public static class OrderStatusDisplay
{
    public static string GetLabel(OrderStatus status) => status switch
    {
        OrderStatus.Draft => "Taslak",
        OrderStatus.Confirmed => "Onaylandı",
        OrderStatus.Cancelled => "İptal edildi",
        _ => "Bilinmiyor"
    };

    public static string GetBadgeClass(OrderStatus status) => status switch
    {
        OrderStatus.Draft => "status-badge--draft",
        OrderStatus.Confirmed => "status-badge--confirmed",
        OrderStatus.Cancelled => "status-badge--cancelled",
        _ => "status-badge--unknown"
    };
}
