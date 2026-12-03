using StockFlow.Domain.Entities;

namespace StockFlow.Tests.Entities;

public sealed class OrderNumberFormatTests
{
    [Theory]
    [InlineData(OrderType.Sale, 2026, 1, "SO-2026-00001")]
    [InlineData(OrderType.Purchase, 2026, 1, "PO-2026-00001")]
    [InlineData(OrderType.Sale, 2027, 42, "SO-2027-00042")]
    [InlineData(OrderType.Purchase, 2026, 99999, "PO-2026-99999")]
    [InlineData(OrderType.Sale, 2026, 100000, "SO-2026-100000")]
    public void Format_ProducesPrefixYearAndAtLeastFiveDigitSequence(
        OrderType type,
        int year,
        int sequence,
        string expected)
    {
        Assert.Equal(expected, OrderNumberFormat.Format(type, year, sequence));
    }

    [Fact]
    public void Format_LongestSupportedValueFitsOrderNumberColumn()
    {
        Assert.True(OrderNumberFormat.Format(OrderType.Purchase, 9999, int.MaxValue).Length <= 32);
    }

    [Theory]
    [InlineData(0, 2026, 1)]
    [InlineData(3, 2026, 1)]
    [InlineData(1, 1999, 1)]
    [InlineData(1, 10000, 1)]
    [InlineData(1, 2026, 0)]
    [InlineData(2, 2026, -5)]
    public void Format_RejectsUndefinedTypeYearOutsideCounterRangeOrNonPositiveSequence(
        int type,
        int year,
        int sequence)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OrderNumberFormat.Format((OrderType)type, year, sequence));
    }
}
