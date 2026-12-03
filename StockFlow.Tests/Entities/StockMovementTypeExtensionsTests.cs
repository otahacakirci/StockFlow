using StockFlow.Domain.Entities;

namespace StockFlow.Tests.Entities;

public sealed class StockMovementTypeExtensionsTests
{
    [Theory]
    [InlineData(StockMovementType.PurchaseIn, 1, true, true)]
    [InlineData(StockMovementType.SaleOut, 2, false, true)]
    [InlineData(StockMovementType.OpeningBalance, 3, true, false)]
    [InlineData(StockMovementType.AdjustmentIn, 4, true, false)]
    [InlineData(StockMovementType.AdjustmentOut, 5, false, false)]
    [InlineData(StockMovementType.ReturnIn, 6, true, true)]
    [InlineData(StockMovementType.ReturnOut, 7, false, true)]
    [InlineData(StockMovementType.TransferIn, 8, true, false)]
    [InlineData(StockMovementType.TransferOut, 9, false, false)]
    public void Type_HasStableStoredValueDirectionAndOrderRequirement(
        StockMovementType type,
        int storedValue,
        bool isInbound,
        bool requiresOrder)
    {
        Assert.Equal(storedValue, (int)type);
        Assert.Equal(isInbound, type.IsInbound());
        Assert.Equal(requiresOrder, type.RequiresOrder());
        Assert.Equal(isInbound ? 5 : -5, type.SignedQuantity(5));
    }

    [Fact]
    public void Theory_CoversEveryDefinedType()
    {
        Assert.Equal(9, Enum.GetValues<StockMovementType>().Length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void UndefinedType_Throws(int value)
    {
        var type = (StockMovementType)value;

        Assert.Throws<ArgumentOutOfRangeException>(() => type.IsInbound());
        Assert.Throws<ArgumentOutOfRangeException>(() => type.RequiresOrder());
    }
}
