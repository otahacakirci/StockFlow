using StockFlow.Domain.Entities;
using StockFlow.Web.Services.Orders;

namespace StockFlow.Tests.Services;

public sealed class OrderStockConfirmationPlannerTests
{
    private readonly OrderStockConfirmationPlanner planner = new();

    [Fact]
    public void CreatePlan_ForSaleWithSufficientStock_ReturnsSaleOutPlan()
    {
        var items = new[]
        {
            Item(11, 3, 10),
            Item(22, 2, 5)
        };

        var decision = planner.CreatePlan(OrderType.Sale, items);

        Assert.True(decision.IsApproved);
        Assert.Empty(decision.Failures);
        var plan = Assert.IsType<OrderStockConfirmationPlan>(decision.Plan);
        Assert.Equal(StockMovementType.SaleOut, plan.MovementType);
        Assert.Equal(7, plan.NewStockQuantities[11]);
        Assert.Equal(3, plan.NewStockQuantities[22]);
    }

    [Fact]
    public void CreatePlan_ForSaleWithInsufficientStock_ReturnsFailureContext()
    {
        var items = new[]
        {
            Item(11, 3, 10),
            Item(22, 6, 5)
        };

        var decision = planner.CreatePlan(OrderType.Sale, items);

        Assert.False(decision.IsApproved);
        Assert.Null(decision.Plan);
        var failure = Assert.Single(decision.Failures);
        Assert.Equal(OrderServiceErrorCodes.InsufficientStock, failure.ErrorCode);
        Assert.Equal(22, failure.ProductId);
        Assert.Equal(6, failure.RequestedQuantity);
        Assert.Equal(5, failure.AvailableQuantity);
    }

    [Fact]
    public void CreatePlan_ForPurchaseWithinRange_ReturnsPurchaseInPlan()
    {
        var items = new[]
        {
            Item(11, 3, 10),
            Item(22, 2, 5)
        };

        var decision = planner.CreatePlan(OrderType.Purchase, items);

        Assert.True(decision.IsApproved);
        Assert.Empty(decision.Failures);
        var plan = Assert.IsType<OrderStockConfirmationPlan>(decision.Plan);
        Assert.Equal(StockMovementType.PurchaseIn, plan.MovementType);
        Assert.Equal(13, plan.NewStockQuantities[11]);
        Assert.Equal(7, plan.NewStockQuantities[22]);
    }

    [Fact]
    public void CreatePlan_ForPurchaseOverflow_ReturnsFailureContext()
    {
        var items = new[]
        {
            Item(11, 3, 10),
            Item(22, 1, int.MaxValue)
        };

        var decision = planner.CreatePlan(OrderType.Purchase, items);

        Assert.False(decision.IsApproved);
        Assert.Null(decision.Plan);
        var failure = Assert.Single(decision.Failures);
        Assert.Equal(OrderServiceErrorCodes.StockQuantityOutOfRange, failure.ErrorCode);
        Assert.Equal(22, failure.ProductId);
        Assert.Equal(1, failure.RequestedQuantity);
        Assert.Equal(int.MaxValue, failure.AvailableQuantity);
    }

    [Fact]
    public void CreatePlan_ForSaleWithSeveralInsufficientItems_ReportsEveryOneInOrder()
    {
        var items = new[]
        {
            Item(11, 11, 10),
            Item(22, 1, 5),
            Item(33, 7, 0)
        };

        var decision = planner.CreatePlan(OrderType.Sale, items);

        Assert.False(decision.IsApproved);
        Assert.Null(decision.Plan);
        Assert.Equal(
            [
                new OrderStockConfirmationFailure(
                    OrderServiceErrorCodes.InsufficientStock, 11, "Ürün 11", "SKU-11", 11, 10),
                new OrderStockConfirmationFailure(
                    OrderServiceErrorCodes.InsufficientStock, 33, "Ürün 33", "SKU-33", 7, 0)
            ],
            decision.Failures);
    }

    [Fact]
    public void CreatePlan_ForPurchaseWithSeveralOverflows_ReportsEveryOne()
    {
        var items = new[]
        {
            Item(11, 1, int.MaxValue),
            Item(22, 1, 5),
            Item(33, 2, int.MaxValue - 1)
        };

        var decision = planner.CreatePlan(OrderType.Purchase, items);

        Assert.Equal([11, 33], decision.Failures.Select(failure => failure.ProductId));
        Assert.All(
            decision.Failures,
            failure => Assert.Equal(OrderServiceErrorCodes.StockQuantityOutOfRange, failure.ErrorCode));
    }

    private static OrderStockConfirmationItem Item(int productId, int requested, int available)
    {
        return new OrderStockConfirmationItem(
            productId,
            $"Ürün {productId}",
            $"SKU-{productId}",
            requested,
            available);
    }
}
