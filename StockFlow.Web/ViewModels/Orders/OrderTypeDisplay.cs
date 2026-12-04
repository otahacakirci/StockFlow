using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Orders;

/// <summary>
/// Sipariş türünün Türkçe UI etiketlerini (docs/GLOSSARY.md §2) ve CSS sınıfını tek yerde tutar.
/// </summary>
public static class OrderTypeDisplay
{
    public static string GetLabel(OrderType type) => type switch
    {
        OrderType.Sale => "Satış",
        OrderType.Purchase => "Satın alma",
        _ => "Bilinmiyor"
    };

    public static string GetPartyLabel(OrderType type) => type switch
    {
        OrderType.Sale => "Müşteri",
        OrderType.Purchase => "Tedarikçi",
        _ => "Taraf"
    };

    public static string GetCssClass(OrderType type) => type switch
    {
        OrderType.Sale => "order-type--sale",
        OrderType.Purchase => "order-type--purchase",
        _ => "order-type--unknown"
    };
}
