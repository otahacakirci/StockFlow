using StockFlow.Domain.Entities;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Tests.ViewModels.Orders;

/// <summary>Sipariş enum'larının UI etiketleri docs/GLOSSARY.md §2 ile aynıdır (FR-UX-06; DB'siz).</summary>
public sealed class OrderDisplayTests
{
    [Theory]
    [InlineData(OrderType.Sale, "Satış", "Müşteri", "order-type--sale")]
    [InlineData(OrderType.Purchase, "Satın alma", "Tedarikçi", "order-type--purchase")]
    [InlineData((OrderType)0, "Bilinmiyor", "Taraf", "order-type--unknown")]
    public void OrderType_HasTurkishLabelsAndCssClass(
        OrderType type,
        string label,
        string partyLabel,
        string cssClass)
    {
        Assert.Equal(label, OrderTypeDisplay.GetLabel(type));
        Assert.Equal(partyLabel, OrderTypeDisplay.GetPartyLabel(type));
        Assert.Equal(cssClass, OrderTypeDisplay.GetCssClass(type));
    }

    [Theory]
    [InlineData(OrderStatus.Draft, "Taslak", "status-badge--draft")]
    [InlineData(OrderStatus.Confirmed, "Onaylandı", "status-badge--confirmed")]
    [InlineData(OrderStatus.Cancelled, "İptal edildi", "status-badge--cancelled")]
    [InlineData((OrderStatus)0, "Bilinmiyor", "status-badge--unknown")]
    public void OrderStatus_HasTurkishLabelAndBadgeClass(OrderStatus status, string label, string badgeClass)
    {
        Assert.Equal(label, OrderStatusDisplay.GetLabel(status));
        Assert.Equal(badgeClass, OrderStatusDisplay.GetBadgeClass(status));
    }

    [Fact]
    public void EveryDefinedValue_HasALabel()
    {
        Assert.All(Enum.GetValues<OrderType>(), type =>
        {
            Assert.NotEqual("Bilinmiyor", OrderTypeDisplay.GetLabel(type));
            Assert.NotEqual("Taraf", OrderTypeDisplay.GetPartyLabel(type));
        });
        Assert.All(
            Enum.GetValues<OrderStatus>(),
            status => Assert.NotEqual("Bilinmiyor", OrderStatusDisplay.GetLabel(status)));
    }
}
