using System.Globalization;

namespace StockFlow.Entities;

/// <summary>
/// İnsan-okunur sipariş numarası biçimi (DEC-016): satışta <c>SO-&lt;yıl&gt;-&lt;sıra&gt;</c>, alışta
/// <c>PO-&lt;yıl&gt;-&lt;sıra&gt;</c>. Sıra en az beş hanedir; 99999'u aşınca hane sayısı büyür.
/// </summary>
internal static class OrderNumberFormat
{
    internal const string SalePrefix = "SO";
    internal const string PurchasePrefix = "PO";

    internal static string Format(OrderType type, int year, int sequence)
    {
        var prefix = type switch
        {
            OrderType.Sale => SalePrefix,
            OrderType.Purchase => PurchasePrefix,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Desteklenmeyen sipariş türü.")
        };

        ArgumentOutOfRangeException.ThrowIfLessThan(year, 2000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{prefix}-{year:D4}-{sequence:D5}");
    }
}
