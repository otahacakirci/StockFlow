using StockFlow.Web.Services.Common;

namespace StockFlow.Tests.Services.Common;

public sealed class UtcDateTimePolicyTests
{
    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    public void FromStorage_KeepsClockValueAndMarksItAsUtc(DateTimeKind kind)
    {
        var stored = new DateTime(2026, 8, 2, 23, 59, 59, kind).AddTicks(9_999_999);

        var result = UtcDateTimePolicy.FromStorage(stored);

        Assert.Equal(TimeSpan.Zero, result.Offset);
        Assert.Equal(stored.Ticks, result.Ticks);
    }

    [Fact]
    public void DayBounds_CoverExactlyOneUtcDayAcrossYearEnd()
    {
        var lastDayOfYear = new DateOnly(2026, 12, 31);

        var start = UtcDateTimePolicy.StartInclusive(lastDayOfYear);
        var end = UtcDateTimePolicy.EndExclusive(lastDayOfYear);

        Assert.Equal(new DateTime(2026, 12, 31, 0, 0, 0), start);
        Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0), end);
        Assert.Equal(DateTimeKind.Utc, start.Kind);
        Assert.Equal(DateTimeKind.Utc, end?.Kind);
    }

    [Fact]
    public void EndExclusive_ForLastCalendarDay_HasNoUpperBound()
    {
        Assert.Null(UtcDateTimePolicy.EndExclusive(DateOnly.MaxValue));
    }
}
