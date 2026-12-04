using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Domain;
using StockFlow.Domain.Entities;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Services;

/// <summary>
/// Reddedilen sipariş yazımları: terminal durum (AC-04), onayda stok aralığı taşması (AC-03) ve sipariş toplamı sınırı.
/// Her test kategori ve kararlı kodu, ardından yeni bir <c>DbContext</c> ile kalıcı durumun (sipariş satırı sürümü dahil)
/// ve stok defterinin değişmediğini doğrular.
/// </summary>
public sealed partial class OrderServiceTests
{
    public static TheoryData<OrderStatus, string> TerminalOperations()
    {
        var data = new TheoryData<OrderStatus, string>();
        foreach (var status in new[] { OrderStatus.Confirmed, OrderStatus.Cancelled })
        {
            foreach (var operation in new[] { "update", "confirm", "cancel", "delete" })
            {
                data.Add(status, operation);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(TerminalOperations))]
    public async Task TerminalOrder_RejectsEveryMutationWithoutChangingPersistentState(
        OrderStatus status,
        string operation)
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 2),
            (seed.SecondProductId, 1)));

        await using (var transitionContext = CreateDbContext())
        {
            var service = CreateService(transitionContext);
            var transition = status == OrderStatus.Confirmed
                ? await service.ConfirmDraftAsync(orderId, await OpenedActionAsync(orderId))
                : await service.CancelDraftAsync(orderId, await OpenedActionAsync(orderId));
            Assert.Equal(status, AssertSuccess(transition).Status);
        }

        var before = await ReadStateAsync(orderId);

        await using (var serviceContext = CreateDbContext())
        {
            var service = CreateService(serviceContext);
            var error = operation switch
            {
                "update" => (await service.UpdateDraftAsync(
                    orderId,
                    await OpenedEditAsync(orderId, PurchaseInput(seed, (seed.ThirdProductId, 5))))).Error,
                "confirm" => (await service.ConfirmDraftAsync(orderId, await OpenedActionAsync(orderId))).Error,
                "cancel" => (await service.CancelDraftAsync(orderId, await OpenedActionAsync(orderId))).Error,
                _ => (await service.DeleteDraftAsync(orderId, await OpenedActionAsync(orderId))).Error
            };

            Assert.NotNull(error);
            Assert.Equal(ServiceErrorCategory.BusinessRule, error.Category);
            Assert.Equal(OrderServiceErrorCodes.OrderNotDraft, error.Code);
        }

        AssertStateUnchanged(before, await ReadStateAsync(orderId));
    }

    [Fact]
    public async Task ConfirmDraftAsync_WhenPurchaseWouldOverflowStock_RejectsWithProductContextAndChangesNothing()
    {
        var seed = await SeedAsync();
        var fullProductId = await AddProductAsync("Full Product", "FULL", price: 1m, stockQuantity: int.MaxValue);
        var orderId = await CreateDraftAsync(PurchaseInput(
            seed,
            (seed.FirstProductId, 3),
            (fullProductId, 1)));
        var before = await ReadStateAsync(orderId);

        await using (var confirmContext = CreateDbContext())
        {
            var result = await CreateService(confirmContext).ConfirmDraftAsync(orderId, await OpenedActionAsync(orderId));

            AssertFailure(
                result,
                ServiceErrorCategory.BusinessRule,
                OrderServiceErrorCodes.StockQuantityOutOfRange);
            var error = Assert.Single(result.Errors);
            Assert.Contains("Full Product (SKU: FULL-", error.Message, StringComparison.Ordinal);
            Assert.EndsWith($"istenen 1, mevcut {int.MaxValue}.", error.Message, StringComparison.Ordinal);
        }

        AssertStateUnchanged(before, await ReadStateAsync(orderId));
        await using var verificationContext = CreateDbContext();
        Assert.False(await OrderMovements(verificationContext).AnyAsync());
    }

    [Fact]
    public async Task CreateDraftAsync_WhenTotalExceedsStorableAmount_ReturnsValidationAndWritesNothing()
    {
        var seed = await SeedAsync();
        var expensiveProductId = await AddProductAsync(
            "Expensive Product",
            "EXPENSIVE",
            price: MonetaryAmount.Maximum,
            stockQuantity: 0);

        await using (var dbContext = CreateDbContext())
        {
            var result = await CreateService(dbContext).CreateDraftAsync(
                SaleInput(seed, (expensiveProductId, 2)),
                CreatorUserId);
            AssertFailure(result, ServiceErrorCategory.Validation, OrderServiceErrorCodes.TotalOutOfRange);
            Assert.Equal(nameof(OrderDraftRequest.Items), result.Error!.Field);
        }

        await using var verificationContext = CreateDbContext();
        Assert.False(await verificationContext.Orders.AnyAsync());
        Assert.False(await verificationContext.OrderItems.AnyAsync());
        Assert.False(await verificationContext.OrderNumberCounters.AnyAsync());
    }

    [Fact]
    public async Task UpdateDraftAsync_WhenTotalExceedsStorableAmount_ReturnsValidationAndKeepsDraft()
    {
        var seed = await SeedAsync();
        var expensiveProductId = await AddProductAsync(
            "Expensive Product",
            "EXPENSIVE",
            price: MonetaryAmount.Maximum,
            stockQuantity: 0);
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 2)));
        var before = await ReadStateAsync(orderId);

        await using (var dbContext = CreateDbContext())
        {
            var result = await CreateService(dbContext).UpdateDraftAsync(
                orderId,
                await OpenedEditAsync(orderId, SaleInput(seed, (seed.FirstProductId, 1), (expensiveProductId, 1))));
            AssertFailure(result, ServiceErrorCategory.Validation, OrderServiceErrorCodes.TotalOutOfRange);
            Assert.Equal(nameof(OrderDraftRequest.Items), result.Error!.Field);
        }

        AssertStateUnchanged(before, await ReadStateAsync(orderId));
    }

    private async Task<int> AddProductAsync(string name, string skuPrefix, decimal price, int stockQuantity)
    {
        await using var dbContext = CreateDbContext();
        var categoryId = await dbContext.Categories.Select(category => category.Id).SingleAsync();
        var product = NewProduct(
            categoryId,
            name: name,
            sku: $"{skuPrefix}-{Guid.NewGuid():N}",
            price: price,
            stockQuantity: stockQuantity);
        dbContext.Products.Add(product);
        await dbContext.SaveChangesAsync();
        return product.Id;
    }

    /// <summary>
    /// Siparişin ve stokların kalıcı durumunu yeni bir bağlamla okur ve okurken stok defteri değişmezini doğrular.
    /// </summary>
    private async Task<PersistedOrderState> ReadStateAsync(int orderId)
    {
        await using var dbContext = CreateDbContext();
        var order = await dbContext.Orders
            .AsNoTracking()
            .Include(candidate => candidate.Items)
            .SingleAsync(candidate => candidate.Id == orderId);
        var stocks = await dbContext.Products
            .OrderBy(product => product.Id)
            .Select(product => product.StockQuantity)
            .ToListAsync();
        var movementCount = await dbContext.StockMovements.CountAsync();
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(dbContext);

        return new PersistedOrderState(
            order.Status,
            order.Type,
            order.TotalAmount,
            order.RowVersion,
            order.Items
                .OrderBy(item => item.ProductId)
                .Select(item => (item.ProductId, item.Quantity, item.UnitPrice))
                .ToList(),
            stocks,
            movementCount);
    }

    private static void AssertStateUnchanged(PersistedOrderState expected, PersistedOrderState actual)
    {
        Assert.Equal(expected.Status, actual.Status);
        Assert.Equal(expected.Type, actual.Type);
        Assert.Equal(expected.TotalAmount, actual.TotalAmount);
        Assert.Equal(expected.RowVersion, actual.RowVersion);
        Assert.Equal(expected.Items, actual.Items);
        Assert.Equal(expected.Stocks, actual.Stocks);
        Assert.Equal(expected.MovementCount, actual.MovementCount);
    }

    private sealed record PersistedOrderState(
        OrderStatus Status,
        OrderType Type,
        decimal TotalAmount,
        byte[] RowVersion,
        IReadOnlyList<(int ProductId, int Quantity, decimal UnitPrice)> Items,
        IReadOnlyList<int> Stocks,
        int MovementCount);
}
