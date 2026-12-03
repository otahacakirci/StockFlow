using StockFlow.Domain;
using StockFlow.Domain.Entities;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Entities;

/// <summary>Order aggregate'inin değişmezleri ve durum geçişleri (DB'siz, AC-22).</summary>
public sealed class OrderTests
{
    private static readonly DateTime ConfirmedAt = new(2026, 8, 2, 9, 30, 0, DateTimeKind.Utc);
    private readonly Category category = NewCategory();

    [Fact]
    public void CreateDraft_SnapshotsCurrentPricesAndCalculatesTotalWithoutTouchingStock()
    {
        var first = NewProduct(category, price: 12.50m, stockQuantity: 3);
        var second = NewProduct(category, price: 4m);

        var order = NewSaleDraft(NewCustomer(), (first, 2), (second, 5));

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(OrderType.Sale, order.Type);
        Assert.Equal(45m, order.TotalAmount);
        Assert.Equal([12.50m, 4m], order.Items.Select(item => item.UnitPrice));
        Assert.Equal(3, first.StockQuantity);
        Assert.Empty(order.StockMovements);
    }

    [Fact]
    public void CreateDraft_TypeFollowsPartyAndKeepsOnlyMatchingParty()
    {
        var customer = NewCustomer();
        var supplier = NewSupplier();
        var product = NewProduct(category);

        var sale = NewSaleDraft(customer, (product, 1));
        var purchase = NewPurchaseDraft(supplier, (product, 1));

        Assert.Same(customer, sale.Customer);
        Assert.Null(sale.Supplier);
        Assert.Null(sale.SupplierId);
        Assert.Equal(OrderType.Purchase, purchase.Type);
        Assert.Same(supplier, purchase.Supplier);
        Assert.Null(purchase.Customer);
        Assert.Null(purchase.CustomerId);
    }

    [Fact]
    public void CreateDraft_WithoutLines_IsRejected()
    {
        AssertRule(DomainRule.OrderItemsRequired, () => NewSaleDraft(NewCustomer()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void CreateDraft_WithNonPositiveQuantity_IsRejected(int quantity)
    {
        var product = NewProduct(category);

        AssertRule(DomainRule.OrderItemQuantityInvalid, () => NewSaleDraft(NewCustomer(), (product, quantity)));
    }

    [Fact]
    public void CreateDraft_WithSameProductTwice_IsRejected()
    {
        var product = NewProduct(category);

        AssertRule(
            DomainRule.OrderDuplicateProduct,
            () => NewSaleDraft(NewCustomer(), (product, 1), (product, 2)));
    }

    [Fact]
    public void CreateDraft_WhenTotalExceedsStorableAmount_IsRejected()
    {
        var product = NewProduct(category, price: MonetaryAmount.Maximum);

        AssertRule(DomainRule.OrderTotalOutOfRange, () => NewSaleDraft(NewCustomer(), (product, 2)));
    }

    [Fact]
    public void ReplaceItems_KeepsSnapshotForRetainedProductAndUsesCurrentPriceForNewProduct()
    {
        var retained = NewProduct(category, price: 10m);
        var removed = NewProduct(category, price: 7m);
        var added = NewProduct(category, price: 3m);
        var order = NewSaleDraft(NewCustomer(), (retained, 1), (removed, 1));
        var retainedItem = order.Items.Single(item => item.Product == retained);
        var removedItem = order.Items.Single(item => item.Product == removed);

        var removedItems = order.ReplaceItems([new OrderLine(retained, 4), new OrderLine(added, 2)]);

        Assert.Equal([removedItem], removedItems);
        Assert.Equal(2, order.Items.Count);
        Assert.Same(retainedItem, order.Items.Single(item => item.Product == retained));
        Assert.Equal(4, retainedItem.Quantity);
        Assert.Equal(10m, retainedItem.UnitPrice);
        Assert.Equal(3m, order.Items.Single(item => item.Product == added).UnitPrice);
        Assert.Equal(46m, order.TotalAmount);
    }

    [Fact]
    public void ReplaceItems_WhenRejected_LeavesItemsAndTotalUnchanged()
    {
        var product = NewProduct(category, price: 10m);
        var expensive = NewProduct(category, price: MonetaryAmount.Maximum);
        var order = NewSaleDraft(NewCustomer(), (product, 2));
        var originalItem = order.Items.Single();

        AssertRule(
            DomainRule.OrderTotalOutOfRange,
            () => order.ReplaceItems([new OrderLine(product, 5), new OrderLine(expensive, 1)]));

        Assert.Same(originalItem, order.Items.Single());
        Assert.Equal(2, originalItem.Quantity);
        Assert.Equal(20m, order.TotalAmount);
    }

    [Fact]
    public void ChangeParty_SwitchesTypeAndClearsPreviousParty()
    {
        var supplier = NewSupplier();
        var order = NewSaleDraft(NewCustomer(), (NewProduct(category), 1));

        order.ChangeParty(OrderParty.Purchase(supplier));

        Assert.Equal(OrderType.Purchase, order.Type);
        Assert.Same(supplier, order.Supplier);
        Assert.Null(order.Customer);
        Assert.Null(order.CustomerId);
    }

    [Fact]
    public void Confirm_Sale_DecreasesStockWritesOneSaleOutPerItemAndConfirms()
    {
        var first = NewProduct(category, price: 5m, stockQuantity: 10);
        var second = NewProduct(category, price: 2m, stockQuantity: 4);
        var order = NewSaleDraft(NewCustomer(), (first, 3), (second, 4));

        order.Confirm(ConfirmedAt);

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(7, first.StockQuantity);
        Assert.Equal(0, second.StockQuantity);
        Assert.Equal(23m, order.TotalAmount);
        Assert.Equal(2, order.StockMovements.Count);
        Assert.All(order.StockMovements, movement =>
        {
            Assert.Equal(StockMovementType.SaleOut, movement.Type);
            Assert.Same(order, movement.Order);
            Assert.Equal(ConfirmedAt, movement.MovementDate);
            Assert.Equal($"Sipariş {order.OrderNumber}: satış stok çıkışı.", movement.Description);
        });
        Assert.Equal([3, 4], order.StockMovements.Select(movement => movement.Quantity));
        AssertLedgerMatchesStock(first);
        AssertLedgerMatchesStock(second);
    }

    [Fact]
    public void Confirm_Purchase_IncreasesStockAndWritesPurchaseIn()
    {
        var product = NewProduct(category, price: 5m, stockQuantity: 2);
        var order = NewPurchaseDraft(NewSupplier(), (product, 6));

        order.Confirm(ConfirmedAt);

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(8, product.StockQuantity);
        var movement = Assert.Single(order.StockMovements);
        Assert.Equal(StockMovementType.PurchaseIn, movement.Type);
        Assert.Equal($"Sipariş {order.OrderNumber}: satın alma stok girişi.", movement.Description);
        AssertLedgerMatchesStock(product);
    }

    [Fact]
    public void Confirm_WhenAnySaleItemIsShort_ChangesNoStockMovementOrStatus()
    {
        var sufficient = NewProduct(category, stockQuantity: 10);
        var insufficient = NewProduct(category, stockQuantity: 1);
        var order = NewSaleDraft(NewCustomer(), (sufficient, 5), (insufficient, 2));

        AssertRule(DomainRule.ProductStockInsufficient, () => order.Confirm(ConfirmedAt));

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(10, sufficient.StockQuantity);
        Assert.Equal(1, insufficient.StockQuantity);
        Assert.Empty(order.StockMovements);
        Assert.Single(sufficient.StockMovements);
        Assert.Single(insufficient.StockMovements);
    }

    [Fact]
    public void Confirm_WhenPurchaseWouldOverflowStock_IsRejectedWithoutChanges()
    {
        var product = NewProduct(category, stockQuantity: int.MaxValue);
        var order = NewPurchaseDraft(NewSupplier(), (product, 1));

        AssertRule(DomainRule.ProductStockOutOfRange, () => order.Confirm(ConfirmedAt));

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(int.MaxValue, product.StockQuantity);
        Assert.Empty(order.StockMovements);
    }

    [Fact]
    public void FindConfirmationStockViolations_WhenEveryItemCanBeApplied_ReturnsEmpty()
    {
        var first = NewProduct(category, stockQuantity: 5);
        var second = NewProduct(category, stockQuantity: 2);

        Assert.Empty(NewSaleDraft(NewCustomer(), (first, 5), (second, 1)).FindConfirmationStockViolations());
        Assert.Empty(NewPurchaseDraft(NewSupplier(), (first, 100)).FindConfirmationStockViolations());
    }

    [Fact]
    public void FindConfirmationStockViolations_Sale_ReportsEveryShortItemInItemOrderWithoutChanges()
    {
        var shortFirst = NewProduct(category, stockQuantity: 1);
        var sufficient = NewProduct(category, stockQuantity: 10);
        var shortSecond = NewProduct(category, stockQuantity: 0);
        var order = NewSaleDraft(NewCustomer(), (shortFirst, 2), (sufficient, 4), (shortSecond, 3));

        var violations = order.FindConfirmationStockViolations();

        Assert.Equal([shortFirst, shortSecond], violations.Select(violation => violation.Item.Product));
        Assert.All(violations, violation => Assert.Equal(DomainRule.ProductStockInsufficient, violation.Rule));
        Assert.Equal([2, 3], violations.Select(violation => violation.Item.Quantity));
        AssertUnchangedDraft(order, (shortFirst, 1), (sufficient, 10), (shortSecond, 0));
    }

    [Fact]
    public void FindConfirmationStockViolations_Purchase_ReportsEveryOverflowingItemWithoutChanges()
    {
        var nearMaximum = NewProduct(category, stockQuantity: int.MaxValue - 1);
        var regular = NewProduct(category, stockQuantity: 3);
        var atMaximum = NewProduct(category, stockQuantity: int.MaxValue);
        var order = NewPurchaseDraft(NewSupplier(), (nearMaximum, 2), (regular, 50), (atMaximum, 1));

        var violations = order.FindConfirmationStockViolations();

        Assert.Equal([nearMaximum, atMaximum], violations.Select(violation => violation.Item.Product));
        Assert.All(violations, violation => Assert.Equal(DomainRule.ProductStockOutOfRange, violation.Rule));
        AssertUnchangedDraft(order, (nearMaximum, int.MaxValue - 1), (regular, 3), (atMaximum, int.MaxValue));
    }

    [Fact]
    public void FindDraftViolation_ReturnsTheRuleCreateDraftWouldReject()
    {
        var product = NewProduct(category, price: 10m);
        var expensive = NewProduct(category, price: MonetaryAmount.Maximum);

        Assert.Null(Order.FindDraftViolation([new OrderLine(product, 3)]));
        Assert.Equal(DomainRule.OrderItemsRequired, Order.FindDraftViolation([]));
        Assert.Equal(DomainRule.OrderItemQuantityInvalid, Order.FindDraftViolation([new OrderLine(product, 0)]));
        Assert.Equal(
            DomainRule.OrderDuplicateProduct,
            Order.FindDraftViolation([new OrderLine(product, 1), new OrderLine(product, 2)]));
        Assert.Equal(DomainRule.OrderTotalOutOfRange, Order.FindDraftViolation([new OrderLine(expensive, 2)]));
    }

    [Fact]
    public void FindReplaceItemsViolation_UsesRetainedSnapshotAndLeavesItemsUnchanged()
    {
        // Fiyat düzenlemesi kalıcı bir kategori kimliği ister; DB'siz testte kimlik doğrudan verilir.
        var retained = NewProduct(categoryId: 1, price: 10m);
        var order = NewSaleDraft(NewCustomer(), (retained, 2));
        var originalItem = order.Items.Single();

        // Korunan kalemin toplamı snapshot'tan hesaplanır; ürün fiyatı sonradan sınırına çıksa bile ihlal yoktur.
        SetPrice(retained, MonetaryAmount.Maximum);
        Assert.Null(order.FindReplaceItemsViolation([new OrderLine(retained, 5)]));

        // Yeni ürün güncel fiyatıyla girer ve toplamı taşırır.
        var expensive = NewProduct(category, price: MonetaryAmount.Maximum);
        Assert.Equal(
            DomainRule.OrderTotalOutOfRange,
            order.FindReplaceItemsViolation([new OrderLine(retained, 1), new OrderLine(expensive, 1)]));

        Assert.Same(originalItem, order.Items.Single());
        Assert.Equal(2, originalItem.Quantity);
        Assert.Equal(10m, originalItem.UnitPrice);
        Assert.Equal(20m, order.TotalAmount);
    }

    [Theory]
    [InlineData(OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Cancelled)]
    public void FindReplaceItemsViolation_OnTerminalOrder_ReturnsOrderNotDraft(OrderStatus status)
    {
        var product = NewProduct(category, price: 5m, stockQuantity: 10);
        var order = NewSaleDraft(NewCustomer(), (product, 2)).WithStatus(status, ConfirmedAt);

        Assert.Equal(DomainRule.OrderNotDraft, order.FindReplaceItemsViolation([new OrderLine(product, 1)]));
        Assert.Equal(2, order.Items.Single().Quantity);
    }

    [Fact]
    public void Cancel_MovesDraftToCancelledWithoutStockMovements()
    {
        var product = NewProduct(category, stockQuantity: 5);
        var order = NewSaleDraft(NewCustomer(), (product, 2));

        order.Cancel();

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(5, product.StockQuantity);
        Assert.Empty(order.StockMovements);
    }

    [Fact]
    public void EnsureDeletable_AllowsDraft()
    {
        var order = NewSaleDraft(NewCustomer(), (NewProduct(category), 1));

        order.EnsureDeletable();
    }

    public static TheoryData<string, string> TerminalOperations()
    {
        var data = new TheoryData<string, string>();
        foreach (var state in new[] { "confirmed", "cancelled" })
        {
            foreach (var operation in new[] { "confirm", "cancel", "change-party", "replace-items", "delete" })
            {
                data.Add(state, operation);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(TerminalOperations))]
    public void TerminalOrder_RejectsEveryMutationWithoutChanges(string state, string operation)
    {
        var product = NewProduct(category, price: 5m, stockQuantity: 10);
        var order = NewSaleDraft(NewCustomer(), (product, 2));
        if (state == "confirmed")
        {
            order.Confirm(ConfirmedAt);
        }
        else
        {
            order.Cancel();
        }

        var status = order.Status;
        var stock = product.StockQuantity;
        var movementCount = order.StockMovements.Count;
        var item = order.Items.Single();

        Action mutation = operation switch
        {
            "confirm" => () => order.Confirm(ConfirmedAt),
            "cancel" => order.Cancel,
            "change-party" => () => order.ChangeParty(OrderParty.Purchase(NewSupplier())),
            "replace-items" => () => order.ReplaceItems([new OrderLine(product, 7)]),
            _ => order.EnsureDeletable
        };

        AssertRule(DomainRule.OrderNotDraft, mutation);

        Assert.Equal(status, order.Status);
        Assert.Equal(OrderType.Sale, order.Type);
        Assert.Equal(stock, product.StockQuantity);
        Assert.Equal(movementCount, order.StockMovements.Count);
        Assert.Same(item, order.Items.Single());
        Assert.Equal(2, item.Quantity);
    }

    private static void AssertUnchangedDraft(Order order, params (Product Product, int Stock)[] expectedStocks)
    {
        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Empty(order.StockMovements);
        foreach (var (product, stock) in expectedStocks)
        {
            Assert.Equal(stock, product.StockQuantity);
            AssertLedgerMatchesStock(product);
        }
    }

    private static void AssertLedgerMatchesStock(Product product)
    {
        Assert.Equal(
            product.StockQuantity,
            product.StockMovements.Sum(movement => movement.Type.SignedQuantity(movement.Quantity)));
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
