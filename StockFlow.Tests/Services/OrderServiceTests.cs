using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Application.Products;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Infrastructure.Identity;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Services;

public sealed partial class OrderServiceTests : SqlServerDatabaseTestBase
{
    private const string CreatorUserId = "order-service-test-user";
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 8, 26, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateDraftAsync_CreatesSaleAndPurchaseWithServerPricesWithoutChangingStock()
    {
        var seed = await SeedAsync();

        await using (var dbContext = CreateDbContext())
        {
            var service = CreateService(dbContext);
            var saleResult = await service.CreateDraftAsync(
                SaleInput(seed, (seed.FirstProductId, 2)),
                CreatorUserId);
            var purchaseResult = await service.CreateDraftAsync(
                PurchaseInput(seed, (seed.SecondProductId, 3)),
                CreatorUserId);

            var sale = AssertSuccess(saleResult);
            var purchase = AssertSuccess(purchaseResult);

            Assert.Equal(OrderStatus.Draft, sale.Status);
            Assert.Equal(25.00m, sale.TotalAmount);
            Assert.Equal(OrderStatus.Draft, purchase.Status);
            Assert.Equal(21.75m, purchase.TotalAmount);
            Assert.Equal("SO-2026-00001", sale.OrderNumber);
            Assert.Equal("PO-2026-00001", purchase.OrderNumber);
        }

        await using var verificationContext = CreateDbContext();
        var orders = await verificationContext.Orders
            .Include(order => order.Items)
            .OrderBy(order => order.Type)
            .ToListAsync();
        var products = await verificationContext.Products
            .OrderBy(product => product.Id)
            .ToListAsync();

        Assert.Equal(2, orders.Count);
        var saleOrder = Assert.Single(orders, order => order.Type == OrderType.Sale);
        Assert.Equal(seed.CustomerId, saleOrder.CustomerId);
        Assert.Null(saleOrder.SupplierId);
        Assert.Equal(CreatorUserId, saleOrder.CreatedByUserId);
        Assert.Equal(FixedUtcNow.UtcDateTime, saleOrder.OrderDate);
        Assert.Equal(12.50m, Assert.Single(saleOrder.Items).UnitPrice);
        Assert.Equal(25.00m, saleOrder.TotalAmount);

        var purchaseOrder = Assert.Single(orders, order => order.Type == OrderType.Purchase);
        Assert.Equal(seed.SupplierId, purchaseOrder.SupplierId);
        Assert.Null(purchaseOrder.CustomerId);
        Assert.Equal(7.25m, Assert.Single(purchaseOrder.Items).UnitPrice);
        Assert.Equal(21.75m, purchaseOrder.TotalAmount);
        Assert.Equal(10, products.Single(product => product.Id == seed.FirstProductId).StockQuantity);
        Assert.Equal(5, products.Single(product => product.Id == seed.SecondProductId).StockQuantity);
        Assert.Empty(await OrderMovements(verificationContext).ToListAsync());
    }

    [Fact]
    public async Task UpdateDraftAsync_PreservesExistingSnapshotAndUsesCurrentPriceForNewItem()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 1),
            (seed.SecondProductId, 1)));

        await using (var priceContext = CreateDbContext())
        {
            var firstProduct = await priceContext.Products.FindAsync(seed.FirstProductId);
            Assert.NotNull(firstProduct);
            SetPrice(firstProduct, 99.00m);
            await priceContext.SaveChangesAsync();
        }

        await using (var updateContext = CreateDbContext())
        {
            var service = CreateService(updateContext);
            var result = await service.UpdateDraftAsync(
                orderId,
                await OpenedEditAsync(orderId, PurchaseInput(
                    seed,
                    (seed.FirstProductId, 2),
                    (seed.ThirdProductId, 3))));

            var updated = AssertSuccess(result);
            Assert.Equal(OrderStatus.Draft, updated.Status);
            Assert.Equal(34.00m, updated.TotalAmount);
        }

        await using var verificationContext = CreateDbContext();
        var order = await verificationContext.Orders
            .Include(candidate => candidate.Items)
            .SingleAsync(candidate => candidate.Id == orderId);

        Assert.Equal(OrderType.Purchase, order.Type);
        Assert.Null(order.CustomerId);
        Assert.Equal(seed.SupplierId, order.SupplierId);
        Assert.Equal(2, order.Items.Count);
        Assert.Equal(
            12.50m,
            order.Items.Single(item => item.ProductId == seed.FirstProductId).UnitPrice);
        Assert.Equal(
            3.00m,
            order.Items.Single(item => item.ProductId == seed.ThirdProductId).UnitPrice);
        Assert.DoesNotContain(order.Items, item => item.ProductId == seed.SecondProductId);
        Assert.Empty(await OrderMovements(verificationContext).ToListAsync());
        var stocks = await verificationContext.Products
            .OrderBy(product => product.Id)
            .Select(product => product.StockQuantity)
            .ToListAsync();
        Assert.Equal([10, 5, 8], stocks);
    }

    [Fact]
    public async Task ConfirmDraftAsync_ForPurchase_IncreasesStockAndCreatesPurchaseInMovements()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(PurchaseInput(
            seed,
            (seed.FirstProductId, 3),
            (seed.SecondProductId, 4)));

        // Taslaktan sonra ürün fiyatı değişse de onay taslaktaki fiyat snapshot'larını ve toplamı korur (AC-01).
        await using (var priceContext = CreateDbContext())
        {
            var firstProduct = await priceContext.Products.FindAsync(seed.FirstProductId);
            Assert.NotNull(firstProduct);
            SetPrice(firstProduct, 99.00m);
            await priceContext.SaveChangesAsync();
        }

        await using (var confirmContext = CreateDbContext())
        {
            var result = await CreateService(confirmContext).ConfirmDraftAsync(orderId, await OpenedActionAsync(orderId));
            var confirmed = AssertSuccess(result);

            Assert.Equal(OrderStatus.Confirmed, confirmed.Status);
            Assert.Equal(66.50m, confirmed.TotalAmount);
        }

        await using var verificationContext = CreateDbContext();
        var order = await verificationContext.Orders
            .Include(candidate => candidate.Items)
            .SingleAsync(candidate => candidate.Id == orderId);
        var products = await verificationContext.Products.OrderBy(product => product.Id).ToListAsync();
        var movements = await verificationContext.StockMovements
            .Where(movement => movement.OrderId == orderId)
            .OrderBy(movement => movement.ProductId)
            .ToListAsync();

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(66.50m, order.TotalAmount);
        Assert.Equal(12.50m, order.Items.Single(item => item.ProductId == seed.FirstProductId).UnitPrice);
        Assert.Equal(7.25m, order.Items.Single(item => item.ProductId == seed.SecondProductId).UnitPrice);
        Assert.Equal(13, products.Single(product => product.Id == seed.FirstProductId).StockQuantity);
        Assert.Equal(9, products.Single(product => product.Id == seed.SecondProductId).StockQuantity);
        Assert.Equal(
            [(seed.FirstProductId, 3), (seed.SecondProductId, 4)],
            movements.Select(movement => (movement.ProductId, movement.Quantity)));
        Assert.All(movements, movement =>
        {
            Assert.Equal(StockMovementType.PurchaseIn, movement.Type);
            Assert.Equal(FixedUtcNow.UtcDateTime, movement.MovementDate);
            Assert.Contains(order.OrderNumber, movement.Description, StringComparison.Ordinal);
        });
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);
    }

    [Fact]
    public async Task ConfirmDraftAsync_ForSale_DecreasesStockAndCreatesSaleOutMovements()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 4),
            (seed.SecondProductId, 2)));

        await using (var confirmContext = CreateDbContext())
        {
            var result = await CreateService(confirmContext).ConfirmDraftAsync(orderId, await OpenedActionAsync(orderId));
            Assert.Equal(OrderStatus.Confirmed, AssertSuccess(result).Status);
        }

        await using var verificationContext = CreateDbContext();
        var order = await verificationContext.Orders.SingleAsync(candidate => candidate.Id == orderId);
        var products = await verificationContext.Products.OrderBy(product => product.Id).ToListAsync();
        var movements = await verificationContext.StockMovements
            .Where(movement => movement.OrderId == orderId)
            .OrderBy(movement => movement.ProductId)
            .ToListAsync();

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(64.50m, order.TotalAmount);
        Assert.Equal(6, products.Single(product => product.Id == seed.FirstProductId).StockQuantity);
        Assert.Equal(3, products.Single(product => product.Id == seed.SecondProductId).StockQuantity);
        Assert.Equal(
            [(seed.FirstProductId, 4), (seed.SecondProductId, 2)],
            movements.Select(movement => (movement.ProductId, movement.Quantity)));
        Assert.All(movements, movement => Assert.Equal(StockMovementType.SaleOut, movement.Type));
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);
    }

    [Fact]
    public async Task ConfirmDraftAsync_WhenOneSaleItemHasInsufficientStock_LeavesNoPartialChanges()
    {
        var seed = await SeedAsync(secondProductStock: 1);
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 2),
            (seed.SecondProductId, 2)));
        var before = await ReadStateAsync(orderId);

        await using (var confirmContext = CreateDbContext())
        {
            var result = await CreateService(confirmContext).ConfirmDraftAsync(orderId, await OpenedActionAsync(orderId));
            AssertFailure(
                result,
                ServiceErrorCategory.BusinessRule,
                OrderServiceErrorCodes.InsufficientStock);
            Assert.Single(result.Errors);
        }

        AssertStateUnchanged(before, await ReadStateAsync(orderId));

        await using var verificationContext = CreateDbContext();
        var order = await verificationContext.Orders.SingleAsync(candidate => candidate.Id == orderId);
        var products = await verificationContext.Products.OrderBy(product => product.Id).ToListAsync();

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(10, products.Single(product => product.Id == seed.FirstProductId).StockQuantity);
        Assert.Equal(1, products.Single(product => product.Id == seed.SecondProductId).StockQuantity);
        Assert.False(await OrderMovements(verificationContext).AnyAsync());
    }

    [Fact]
    public async Task ConfirmDraftAsync_WhenTwoSaleItemsAreInsufficient_ReportsBothAndChangesNothing()
    {
        var seed = await SeedAsync(secondProductStock: 1);
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 11),
            (seed.SecondProductId, 2),
            (seed.ThirdProductId, 1)));
        var before = await ReadStateAsync(orderId);

        await using (var confirmContext = CreateDbContext())
        {
            var result = await CreateService(confirmContext).ConfirmDraftAsync(orderId, await OpenedActionAsync(orderId));

            AssertFailure(
                result,
                ServiceErrorCategory.BusinessRule,
                OrderServiceErrorCodes.InsufficientStock);
            Assert.Equal(2, result.Errors.Count);
            Assert.All(
                result.Errors,
                error => Assert.Equal(OrderServiceErrorCodes.InsufficientStock, error.Code));
            Assert.Contains("First Product (SKU: FIRST-", result.Errors[0].Message, StringComparison.Ordinal);
            Assert.EndsWith("istenen 11, mevcut 10.", result.Errors[0].Message, StringComparison.Ordinal);
            Assert.Contains("Second Product (SKU: SECOND-", result.Errors[1].Message, StringComparison.Ordinal);
            Assert.EndsWith("istenen 2, mevcut 1.", result.Errors[1].Message, StringComparison.Ordinal);
        }

        AssertStateUnchanged(before, await ReadStateAsync(orderId));

        await using var verificationContext = CreateDbContext();
        var order = await verificationContext.Orders.SingleAsync(candidate => candidate.Id == orderId);
        var stocks = await verificationContext.Products
            .OrderBy(product => product.Id)
            .Select(product => product.StockQuantity)
            .ToListAsync();

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal([10, 1, 8], stocks);
        Assert.False(await OrderMovements(verificationContext).AnyAsync());
    }

    [Fact]
    public async Task ConfirmDraftAsync_WhenPersistenceFailsAfterSave_RollsBackAllChanges()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(PurchaseInput(
            seed,
            (seed.FirstProductId, 3),
            (seed.SecondProductId, 2)));

        await using (var failingContext = CreateDbContext(new ThrowAfterSaveChangesInterceptor()))
        {
            var service = CreateService(failingContext);
            var action = await OpenedActionAsync(orderId);
            await Assert.ThrowsAsync<TestPersistenceException>(
                () => service.ConfirmDraftAsync(orderId, action));
            Assert.Empty(failingContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        var order = await verificationContext.Orders.SingleAsync(candidate => candidate.Id == orderId);
        var products = await verificationContext.Products.OrderBy(product => product.Id).ToListAsync();

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(10, products.Single(product => product.Id == seed.FirstProductId).StockQuantity);
        Assert.Equal(5, products.Single(product => product.Id == seed.SecondProductId).StockQuantity);
        Assert.False(await OrderMovements(verificationContext).AnyAsync());
    }

    [Fact]
    public async Task CancelDraftAsync_MakesOrderTerminalWithoutChangingStock()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 2)));

        await using (var serviceContext = CreateDbContext())
        {
            var service = CreateService(serviceContext);
            Assert.Equal(
                OrderStatus.Cancelled,
                AssertSuccess(await service.CancelDraftAsync(orderId, await OpenedActionAsync(orderId))).Status);
        }

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            OrderStatus.Cancelled,
            await verificationContext.Orders
                .Where(order => order.Id == orderId)
                .Select(order => order.Status)
                .SingleAsync());
        Assert.Equal(
            10,
            await verificationContext.Products
                .Where(product => product.Id == seed.FirstProductId)
                .Select(product => product.StockQuantity)
                .SingleAsync());
        Assert.False(await OrderMovements(verificationContext).AnyAsync());
    }

    [Fact]
    public async Task DeleteDraftAsync_RemovesOrderAndItems()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 2),
            (seed.SecondProductId, 1)));

        await using (var deleteContext = CreateDbContext())
        {
            var result = await CreateService(deleteContext).DeleteDraftAsync(orderId, await OpenedActionAsync(orderId));
            Assert.True(result.IsSuccess);
            Assert.Null(result.Error);
        }

        await using var verificationContext = CreateDbContext();
        Assert.False(await verificationContext.Orders.AnyAsync(order => order.Id == orderId));
        Assert.False(await verificationContext.OrderItems.AnyAsync(item => item.OrderId == orderId));
        Assert.False(await OrderMovements(verificationContext).AnyAsync());
        var stocks = await verificationContext.Products
            .OrderBy(product => product.Id)
            .Select(product => product.StockQuantity)
            .ToListAsync();
        Assert.Equal([10, 5, 8], stocks);
    }

    [Fact]
    public async Task DeleteDraftAsync_WhenStockMovementHistoryExists_RejectsWithoutChangingData()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 2)));

        await using (var historyContext = CreateDbContext())
        {
            // Domain bir Draft'a hareket yazmaz; savunma kontrolünü denemek için bozuk geçmiş ham SQL ile kurulur.
            await RawStockMovements.InsertAsync(
                historyContext,
                seed.FirstProductId,
                orderId,
                StockMovementType.SaleOut,
                quantity: 2,
                "Test hareket geçmişi.",
                FixedUtcNow.UtcDateTime);
        }

        await using (var deleteContext = CreateDbContext())
        {
            AssertFailure(
                await CreateService(deleteContext).DeleteDraftAsync(orderId, await OpenedActionAsync(orderId)),
                ServiceErrorCategory.BusinessRule,
                OrderServiceErrorCodes.DraftHasStockMovements);
        }

        await using var verificationContext = CreateDbContext();
        Assert.True(await verificationContext.Orders.AnyAsync(order => order.Id == orderId));
        Assert.True(await verificationContext.OrderItems.AnyAsync(item => item.OrderId == orderId));
        Assert.True(await verificationContext.StockMovements.AnyAsync(
            movement => movement.OrderId == orderId));
        Assert.Equal(
            10,
            await verificationContext.Products
                .Where(product => product.Id == seed.FirstProductId)
                .Select(product => product.StockQuantity)
                .SingleAsync());
    }

    [Fact]
    public async Task CreateDraftAsync_ReturnsCategorizedErrorsForInvalidInput()
    {
        var seed = await SeedAsync();

        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        var invalidParty = SaleInput(seed, (seed.FirstProductId, 1)) with { SupplierId = seed.SupplierId };
        AssertFailure(
            await service.CreateDraftAsync(invalidParty, CreatorUserId),
            ServiceErrorCategory.Validation,
            OrderServiceErrorCodes.InvalidParty);

        AssertFailure(
            await service.CreateDraftAsync(
                SaleInput(
                    seed,
                    (seed.FirstProductId, 1),
                    (seed.FirstProductId, 2)),
                CreatorUserId),
            ServiceErrorCategory.Validation,
            OrderServiceErrorCodes.DuplicateProduct);

        AssertFailure(
            await service.CreateDraftAsync(
                SaleInput(seed, (seed.FirstProductId, 0)),
                CreatorUserId),
            ServiceErrorCategory.Validation,
            OrderServiceErrorCodes.InvalidQuantity);

        AssertFailure(
            await service.CreateDraftAsync(
                SaleInput(seed, (int.MaxValue, 1)),
                CreatorUserId),
            ServiceErrorCategory.NotFound,
            ProductServiceErrorCodes.ProductNotFound);

        AssertFailure(
            await service.CreateDraftAsync(
                SaleInput(seed, (seed.FirstProductId, 1)),
                "missing-user"),
            ServiceErrorCategory.NotFound,
            OrderServiceErrorCodes.UserNotFound);
    }

    private async Task<SeedData> SeedAsync(int secondProductStock = 5)
    {
        await using var dbContext = CreateDbContext();
        var category = NewCategory("Service Test Category");
        var customer = NewCustomer("Service Test Customer");
        var supplier = NewSupplier("Service Test Supplier");
        var firstProduct = NewProduct(
            category,
            name: "First Product",
            sku: $"FIRST-{Guid.NewGuid():N}",
            price: 12.50m,
            stockQuantity: 10,
            minimumStockQuantity: 2);
        var secondProduct = NewProduct(
            category,
            name: "Second Product",
            sku: $"SECOND-{Guid.NewGuid():N}",
            price: 7.25m,
            stockQuantity: secondProductStock,
            minimumStockQuantity: 1);
        var thirdProduct = NewProduct(
            category,
            name: "Third Product",
            sku: $"THIRD-{Guid.NewGuid():N}",
            price: 3.00m,
            stockQuantity: 8,
            minimumStockQuantity: 1);
        var user = new ApplicationUser
        {
            Id = CreatorUserId,
            UserName = "order-service-user",
            NormalizedUserName = "ORDER-SERVICE-USER",
            Email = "order-service@stockflow.test",
            NormalizedEmail = "ORDER-SERVICE@STOCKFLOW.TEST",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N")
        };

        dbContext.AddRange(customer, supplier, firstProduct, secondProduct, thirdProduct, user);
        await dbContext.SaveChangesAsync();

        return new SeedData(
            customer.Id,
            supplier.Id,
            firstProduct.Id,
            secondProduct.Id,
            thirdProduct.Id);
    }

    /// <summary>
    /// Siparişe bağlı hareketler. Seed ürünlerinin başlangıç stoğu siparişsiz <c>OpeningBalance</c> olarak yazıldığından
    /// sipariş akışının yazdığı (veya yazmadığı) hareketler bu filtreyle doğrulanır.
    /// </summary>
    private static IQueryable<StockMovement> OrderMovements(ApplicationDbContext dbContext)
    {
        return dbContext.StockMovements.Where(movement => movement.OrderId != null);
    }

    // DEC-019: eylem isteği, sayfanın açıldığı andaki gibi siparişin güncel satır sürümünü taşır.
    private async Task<OrderDraftActionRequest> OpenedActionAsync(int orderId)
    {
        await using var dbContext = CreateDbContext();
        return new OrderDraftActionRequest { RowVersion = await RowVersions.OfOrderAsync(dbContext, orderId) };
    }

    // DEC-019: düzenleme isteği, formun açıldığı andaki gibi siparişin güncel satır sürümünü taşır.
    private async Task<OrderDraftRequest> OpenedEditAsync(int orderId, OrderDraftRequest input)
    {
        await using var dbContext = CreateDbContext();
        return input with { RowVersion = await RowVersions.OfOrderAsync(dbContext, orderId) };
    }

    private async Task<int> CreateDraftAsync(OrderDraftRequest input)
    {
        await using var dbContext = CreateDbContext();
        var result = await CreateService(dbContext).CreateDraftAsync(input, CreatorUserId);
        return AssertSuccess(result).OrderId;
    }

    private static OrderService CreateService(
        ApplicationDbContext dbContext,
        TimeProvider? timeProvider = null)
    {
        return TestServices.CreateOrderService(
            dbContext,
            NullLogger<OrderService>.Instance,
            timeProvider ?? new FixedTimeProvider());
    }

    private static OrderDraftRequest SaleInput(
        SeedData seed,
        params (int ProductId, int Quantity)[] items)
    {
        return DraftInput(OrderType.Sale, seed.CustomerId, null, items);
    }

    private static OrderDraftRequest PurchaseInput(
        SeedData seed,
        params (int ProductId, int Quantity)[] items)
    {
        return DraftInput(OrderType.Purchase, null, seed.SupplierId, items);
    }

    private static OrderDraftRequest DraftInput(
        OrderType type,
        int? customerId,
        int? supplierId,
        params (int ProductId, int Quantity)[] items)
    {
        return new OrderDraftRequest
        {
            Type = type,
            CustomerId = customerId,
            SupplierId = supplierId,
            Items = items
                .Select(item => new OrderItemRequest
                {
                    ProductId = item.ProductId,
                    Quantity = item.Quantity
                })
                .ToList()
        };
    }

    private static OrderMutationResult AssertSuccess(
        ServiceResult<OrderMutationResult> result)
    {
        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        return Assert.IsType<OrderMutationResult>(result.Value);
    }

    private static void AssertFailure<T>(
        ServiceResult<T> result,
        ServiceErrorCategory category,
        string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.NotNull(result.Error);
        Assert.Equal(category, result.Error.Category);
        Assert.Equal(code, result.Error.Code);
    }

    private static void AssertFailure(
        ServiceResult result,
        ServiceErrorCategory category,
        string code)
    {
        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(category, result.Error.Category);
        Assert.Equal(code, result.Error.Code);
    }

    private sealed record SeedData(
        int CustomerId,
        int SupplierId,
        int FirstProductId,
        int SecondProductId,
        int ThirdProductId);

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return FixedUtcNow;
        }
    }

    private sealed class ThrowAfterSaveChangesInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            throw new TestPersistenceException();
        }
    }

    private sealed class TestPersistenceException : Exception;
}
