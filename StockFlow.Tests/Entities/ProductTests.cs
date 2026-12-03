using StockFlow.Domain;
using StockFlow.Domain.Entities;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Entities;

/// <summary>Product değişmezleri ve stok defteri kuralı (DB'siz, AC-22).</summary>
public sealed class ProductTests
{
    private static readonly DateTime OpenedAt = new(2026, 8, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly Category category = NewCategory();

    [Fact]
    public void Create_WithOpeningStock_AddsSingleOrderlessOpeningBalance()
    {
        var product = Product.Create("  Kalem  ", "  SKU-1 ", 12.5m, 2, category, 7, OpenedAt);

        Assert.Equal("Kalem", product.Name);
        Assert.Equal("SKU-1", product.Sku);
        Assert.Equal(7, product.StockQuantity);
        Assert.Same(category, product.Category);
        var movement = Assert.Single(product.StockMovements);
        Assert.Equal(StockMovementType.OpeningBalance, movement.Type);
        Assert.Equal(7, movement.Quantity);
        Assert.Null(movement.Order);
        Assert.Null(movement.OrderId);
        Assert.Equal(OpenedAt, movement.MovementDate);
        Assert.Equal(Product.OpeningBalanceDescription, movement.Description);
    }

    [Fact]
    public void Create_WithZeroOpeningStock_WritesNoMovement()
    {
        var product = Product.Create("Kalem", "SKU-1", 1m, 0, 3, 0, OpenedAt);

        Assert.Equal(3, product.CategoryId);
        Assert.Equal(0, product.StockQuantity);
        Assert.Empty(product.StockMovements);
    }

    public static TheoryData<decimal> InvalidPrices => new() { 0m, -1m, 1.005m };

    [Theory]
    [MemberData(nameof(InvalidPrices))]
    public void Create_WithInvalidPrice_IsRejected(decimal price)
    {
        AssertRule(DomainRule.ProductPriceInvalid, () => NewProduct(category, price: price));
    }

    [Fact]
    public void Create_WithPriceAboveStorableAmount_IsRejected()
    {
        AssertRule(
            DomainRule.ProductPriceInvalid,
            () => NewProduct(category, price: MonetaryAmount.Maximum + 0.01m));
    }

    [Fact]
    public void Create_WithNegativeMinimumStock_IsRejected()
    {
        AssertRule(DomainRule.ValueOutOfRange, () => NewProduct(category, minimumStockQuantity: -1));
    }

    [Fact]
    public void Create_WithNegativeOpeningStock_IsRejected()
    {
        AssertRule(DomainRule.ProductStockOutOfRange, () => NewProduct(category, stockQuantity: -1));
    }

    [Fact]
    public void Create_WithoutValidCategoryId_IsRejected()
    {
        AssertRule(DomainRule.ValueOutOfRange, () => NewProduct(categoryId: 0));
    }

    [Theory]
    [InlineData("", "SKU", DomainRule.ValueRequired)]
    [InlineData("Ad", "   ", DomainRule.ValueRequired)]
    public void Create_WithBlankText_IsRejected(string name, string sku, DomainRule expected)
    {
        AssertRule(expected, () => NewProduct(category, name: name, sku: sku));
    }

    [Fact]
    public void Create_WithTooLongNameOrSku_IsRejected()
    {
        AssertRule(
            DomainRule.ValueTooLong,
            () => NewProduct(category, name: new string('a', Product.MaximumNameLength + 1)));
        AssertRule(
            DomainRule.ValueTooLong,
            () => NewProduct(category, sku: new string('s', Product.MaximumSkuLength + 1)));
    }

    [Fact]
    public void UpdateDetails_ChangesDetailsButNeverStockOrLedger()
    {
        var product = NewProduct(category, price: 5m, stockQuantity: 4);

        product.UpdateDetails("Yeni", "NEW-SKU", 9.99m, 6, 42);

        Assert.Equal("Yeni", product.Name);
        Assert.Equal("NEW-SKU", product.Sku);
        Assert.Equal(9.99m, product.Price);
        Assert.Equal(6, product.MinimumStockQuantity);
        Assert.Equal(42, product.CategoryId);
        Assert.Equal(4, product.StockQuantity);
        Assert.Single(product.StockMovements);
    }

    [Fact]
    public void UpdateDetails_WhenRejected_LeavesProductUnchanged()
    {
        var product = NewProduct(category, name: "Eski", price: 5m);

        AssertRule(DomainRule.ProductPriceInvalid, () => product.UpdateDetails("Yeni", "SKU", 0m, 1, 1));

        Assert.Equal("Eski", product.Name);
        Assert.Equal(5m, product.Price);
    }

    [Fact]
    public void AdjustStock_WritesMatchingMovementAndKeepsLedgerEqualToStock()
    {
        var product = NewProduct(category, stockQuantity: 5);

        var inbound = product.AdjustStock(StockMovementType.AdjustmentIn, 3, OpenedAt, "Sayım fazlası.");
        product.AdjustStock(StockMovementType.AdjustmentOut, 6, OpenedAt, "Fire.");

        Assert.Equal(2, product.StockQuantity);
        Assert.Equal(3, product.StockMovements.Count);
        Assert.Same(product, inbound.Product);
        Assert.Equal(
            product.StockQuantity,
            product.StockMovements.Sum(movement => movement.Type.SignedQuantity(movement.Quantity)));
    }

    [Fact]
    public void AdjustStock_BelowZero_IsRejectedWithoutChanges()
    {
        var product = NewProduct(category, stockQuantity: 2);

        Assert.False(product.CanAdjustStock(StockMovementType.AdjustmentOut, 3));
        AssertRule(
            DomainRule.ProductStockInsufficient,
            () => product.AdjustStock(StockMovementType.AdjustmentOut, 3, OpenedAt, "Fire."));

        Assert.Equal(2, product.StockQuantity);
        Assert.Single(product.StockMovements);
    }

    [Fact]
    public void AdjustStock_BeyondIntRange_IsRejectedWithoutChanges()
    {
        var product = NewProduct(category, stockQuantity: int.MaxValue);

        AssertRule(
            DomainRule.ProductStockOutOfRange,
            () => product.AdjustStock(StockMovementType.AdjustmentIn, 1, OpenedAt, "Sayım."));

        Assert.Equal(int.MaxValue, product.StockQuantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AdjustStock_WithNonPositiveQuantity_IsRejected(int quantity)
    {
        var product = NewProduct(category, stockQuantity: 5);

        Assert.False(product.CanAdjustStock(StockMovementType.AdjustmentIn, quantity));
        AssertRule(
            DomainRule.StockMovementQuantityInvalid,
            () => product.AdjustStock(StockMovementType.AdjustmentIn, quantity, OpenedAt, "Sayım."));
    }

    [Fact]
    public void AdjustStock_OrderLinkMustMatchMovementType()
    {
        var product = NewProduct(category, stockQuantity: 5);
        var order = NewSaleDraft(NewCustomer(), (product, 1));

        AssertRule(
            DomainRule.StockMovementOrderMismatch,
            () => product.AdjustStock(StockMovementType.SaleOut, 1, OpenedAt, "Satış."));
        AssertRule(
            DomainRule.StockMovementOrderMismatch,
            () => product.AdjustStock(StockMovementType.AdjustmentIn, 1, OpenedAt, "Sayım.", order));

        Assert.Equal(5, product.StockQuantity);
    }

    [Fact]
    public void AdjustStock_WithBlankDescription_IsRejectedWithoutChanges()
    {
        var product = NewProduct(category, stockQuantity: 5);

        AssertRule(
            DomainRule.ValueRequired,
            () => product.AdjustStock(StockMovementType.AdjustmentIn, 1, OpenedAt, " "));

        Assert.Equal(5, product.StockQuantity);
        Assert.Single(product.StockMovements);
    }

    private static void AssertRule(DomainRule expected, Action action)
    {
        var exception = Assert.Throws<DomainRuleViolationException>(action);
        Assert.Equal(expected, exception.Rule);
    }

    private static void AssertRule(DomainRule expected, Func<object> action)
    {
        var exception = Assert.Throws<DomainRuleViolationException>(action);
        Assert.Equal(expected, exception.Rule);
    }
}
