using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.StockMovements;
using StockFlow.Domain.Entities;
using StockFlow.Tests.Infrastructure;

namespace StockFlow.Tests.Services;

public sealed class StockMovementQueryServiceTests : SqlServerDatabaseTestBase
{
    [Fact]
    public async Task GetListAsync_AppliesRelationshipTypeAndDateFiltersWithSafeProjection()
    {
        var seed = await SeedAsync();
        var expectedMovementId = await SeedMovementAsync(
            seed.FirstProductId,
            seed.PurchaseOrderId,
            StockMovementType.PurchaseIn,
            4,
            "Purchase stock receipt.",
            UtcDate(2, 10));
        await SeedMovementAsync(
            seed.SecondProductId,
            seed.SaleOrderId,
            StockMovementType.SaleOut,
            2,
            "Sale stock issue.",
            UtcDate(2, 12));

        await using var dbContext = CreateDbContext();
        var result = AssertSuccess(await TestServices.CreateStockMovementQueryService(dbContext).GetListAsync(
            new StockMovementListRequest
            {
                ProductId = seed.FirstProductId,
                OrderId = seed.PurchaseOrderId,
                Type = StockMovementType.PurchaseIn,
                StartDate = new DateOnly(2026, 8, 2),
                EndDate = new DateOnly(2026, 8, 2)
            }));

        Assert.Equal(seed.FirstProductId, result.ProductId);
        Assert.Equal(seed.PurchaseOrderId, result.OrderId);
        Assert.Equal(StockMovementType.PurchaseIn, result.Type);
        Assert.Equal(new DateOnly(2026, 8, 2), result.StartDate);
        Assert.Equal(new DateOnly(2026, 8, 2), result.EndDate);
        var movement = Assert.Single(result.Items);
        Assert.Equal(expectedMovementId, movement.Id);
        Assert.Equal(seed.FirstProductName, movement.ProductName);
        Assert.Equal(seed.FirstProductSku, movement.ProductSku);
        Assert.Equal(seed.PurchaseOrderNumber, movement.OrderNumber);
        Assert.Equal(StockMovementType.PurchaseIn, movement.Type);
        Assert.Equal(4, movement.Quantity);
        Assert.Equal("Purchase stock receipt.", movement.Description);
        Assert.Equal(UtcDate(2, 10), movement.MovementDateUtc.UtcDateTime);
        Assert.Equal(TimeSpan.Zero, movement.MovementDateUtc.Offset);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetListAndGetById_ProjectOrderlessOpeningBalanceWithNullOrderReference()
    {
        var seed = await SeedAsync();
        var openingId = await SeedMovementAsync(
            seed.FirstProductId,
            orderId: null,
            StockMovementType.OpeningBalance,
            9,
            "Açılış stoğu.",
            UtcDate(1, 6));
        await SeedMovementAsync(
            seed.FirstProductId,
            seed.PurchaseOrderId,
            StockMovementType.PurchaseIn,
            1,
            "Purchase stock receipt.",
            UtcDate(1, 10));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateStockMovementQueryService(dbContext);
        var list = AssertSuccess(await service.GetListAsync(new StockMovementListRequest
        {
            Type = StockMovementType.OpeningBalance
        }));

        var listed = Assert.Single(list.Items);
        Assert.Equal(openingId, listed.Id);
        Assert.Null(listed.OrderId);
        Assert.Null(listed.OrderNumber);
        Assert.Equal(seed.FirstProductName, listed.ProductName);
        Assert.Equal(StockMovementType.OpeningBalance, listed.Type);

        var detail = AssertSuccess(await service.GetByIdAsync(openingId));
        Assert.Null(detail.OrderId);
        Assert.Null(detail.OrderNumber);
        Assert.Equal(9, detail.Quantity);

        var orderFiltered = AssertSuccess(await service.GetListAsync(new StockMovementListRequest
        {
            OrderId = seed.PurchaseOrderId
        }));
        Assert.DoesNotContain(orderFiltered.Items, movement => movement.Id == openingId);
    }

    [Fact]
    public async Task GetListAsync_FiltersUtcDaysAsHalfOpenRange()
    {
        var boundaries = await SeedDayBoundaryMovementsAsync();

        await using var dbContext = CreateDbContext();
        var result = AssertSuccess(await TestServices.CreateStockMovementQueryService(dbContext).GetListAsync(
            new StockMovementListRequest
            {
                StartDate = new DateOnly(2026, 8, 2),
                EndDate = new DateOnly(2026, 8, 2),
                SortOrder = StockMovementSortOrder.DateAscending
            }));

        Assert.Equal(
            [boundaries.DayStartId, boundaries.DayLastTickId],
            result.Items.Select(movement => movement.Id));
        Assert.Equal(
            [
                new DateTimeOffset(2026, 8, 2, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 8, 3, 0, 0, 0, TimeSpan.Zero).AddTicks(-1)
            ],
            result.Items.Select(movement => movement.MovementDateUtc));
        Assert.All(result.Items, movement =>
            Assert.Equal(TimeSpan.Zero, movement.MovementDateUtc.Offset));
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetListAsync_AppliesEachDateBoundaryOnItsOwn()
    {
        var boundaries = await SeedDayBoundaryMovementsAsync();

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateStockMovementQueryService(dbContext);
        var fromDay = AssertSuccess(await service.GetListAsync(new StockMovementListRequest
        {
            StartDate = new DateOnly(2026, 8, 2),
            SortOrder = StockMovementSortOrder.DateAscending
        }));
        var untilDay = AssertSuccess(await service.GetListAsync(new StockMovementListRequest
        {
            EndDate = new DateOnly(2026, 8, 2),
            SortOrder = StockMovementSortOrder.DateAscending
        }));

        Assert.Equal(
            [boundaries.DayStartId, boundaries.DayLastTickId, boundaries.NextDayStartId],
            fromDay.Items.Select(movement => movement.Id));
        Assert.Equal(
            [boundaries.PreviousDayLastTickId, boundaries.DayStartId, boundaries.DayLastTickId],
            untilDay.Items.Select(movement => movement.Id));
    }

    [Fact]
    public async Task GetListAsync_WhenEndDateIsLastCalendarDay_AppliesNoUpperBound()
    {
        var seed = await SeedAsync();
        var lastTickId = await SeedMovementAsync(
            seed.FirstProductId,
            seed.PurchaseOrderId,
            StockMovementType.PurchaseIn,
            1,
            "Last representable tick.",
            DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc));

        await using var dbContext = CreateDbContext();
        var result = AssertSuccess(await TestServices.CreateStockMovementQueryService(dbContext).GetListAsync(
            new StockMovementListRequest
            {
                StartDate = DateOnly.MaxValue,
                EndDate = DateOnly.MaxValue
            }));

        Assert.Equal(lastTickId, Assert.Single(result.Items).Id);
    }

    [Fact]
    public async Task GetListAsync_AppliesStableDateSortAndServerPagination()
    {
        var seed = await SeedAsync();
        var oldestId = await SeedMovementAsync(
            seed.FirstProductId,
            seed.PurchaseOrderId,
            StockMovementType.PurchaseIn,
            1,
            "Oldest movement.",
            UtcDate(1, 9));
        var firstTiedId = await SeedMovementAsync(
            seed.FirstProductId,
            seed.PurchaseOrderId,
            StockMovementType.PurchaseIn,
            1,
            "First tied movement.",
            UtcDate(3, 9));
        var secondTiedId = await SeedMovementAsync(
            seed.SecondProductId,
            seed.SaleOrderId,
            StockMovementType.SaleOut,
            1,
            "Second tied movement.",
            UtcDate(3, 9));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateStockMovementQueryService(dbContext);
        var descending = AssertSuccess(await service.GetListAsync(
            new StockMovementListRequest
            {
                Page = 1,
                PageSize = 2
            }));

        Assert.Equal(StockMovementSortOrder.DateDescending, descending.SortOrder);
        Assert.Equal(3, descending.TotalCount);
        Assert.Equal(2, descending.TotalPages);
        Assert.Equal([secondTiedId, firstTiedId], descending.Items.Select(item => item.Id));

        var ascendingSecondPage = AssertSuccess(await service.GetListAsync(
            new StockMovementListRequest
            {
                SortOrder = StockMovementSortOrder.DateAscending,
                Page = 2,
                PageSize = 2
            }));

        Assert.Equal(StockMovementSortOrder.DateAscending, ascendingSecondPage.SortOrder);
        Assert.Equal(2, ascendingSecondPage.Page);
        Assert.Equal(secondTiedId, Assert.Single(ascendingSecondPage.Items).Id);

        var ascendingFirst = AssertSuccess(await service.GetListAsync(
            new StockMovementListRequest
            {
                SortOrder = StockMovementSortOrder.DateAscending,
                PageSize = 1
            }));
        Assert.Equal(oldestId, Assert.Single(ascendingFirst.Items).Id);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetListAsync_NormalizesInvalidValuesAndHandlesEmptyResults()
    {
        var seed = await SeedAsync();
        var olderId = await SeedMovementAsync(
            seed.FirstProductId,
            seed.PurchaseOrderId,
            StockMovementType.PurchaseIn,
            1,
            "Older movement.",
            UtcDate(1, 9));
        var newerId = await SeedMovementAsync(
            seed.SecondProductId,
            seed.SaleOrderId,
            StockMovementType.SaleOut,
            1,
            "Newer movement.",
            UtcDate(2, 9));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateStockMovementQueryService(dbContext);
        var normalized = AssertSuccess(await service.GetListAsync(
            new StockMovementListRequest
            {
                ProductId = -1,
                OrderId = 0,
                Type = (StockMovementType)int.MaxValue,
                SortOrder = (StockMovementSortOrder)int.MaxValue,
                Page = int.MaxValue,
                PageSize = int.MaxValue
            }));

        Assert.Null(normalized.ProductId);
        Assert.Null(normalized.OrderId);
        Assert.Null(normalized.Type);
        Assert.Equal(StockMovementSortOrder.DateDescending, normalized.SortOrder);
        Assert.Equal(1, normalized.Page);
        Assert.Equal(100, normalized.PageSize);
        Assert.Equal([newerId, olderId], normalized.Items.Select(item => item.Id));

        var empty = AssertSuccess(await service.GetListAsync(new StockMovementListRequest
        {
            ProductId = int.MaxValue,
            Page = -1,
            PageSize = 0
        }));

        Assert.Equal(int.MaxValue, empty.ProductId);
        Assert.Equal(1, empty.Page);
        Assert.Equal(20, empty.PageSize);
        Assert.Equal(0, empty.TotalCount);
        Assert.Equal(0, empty.TotalPages);
        Assert.Empty(empty.Items);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetListAsync_WhenDateRangeIsReversed_ReturnsValidation()
    {
        await using var dbContext = CreateDbContext();
        var result = await TestServices.CreateStockMovementQueryService(dbContext).GetListAsync(
            new StockMovementListRequest
            {
                StartDate = new DateOnly(2026, 8, 3),
                EndDate = new DateOnly(2026, 8, 2)
            });

        AssertFailure(
            result,
            ServiceErrorCategory.Validation,
            StockMovementQueryServiceErrorCodes.InvalidDateRange);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsProjectionAndNotFound()
    {
        var seed = await SeedAsync();
        var movementId = await SeedMovementAsync(
            seed.SecondProductId,
            seed.SaleOrderId,
            StockMovementType.SaleOut,
            3,
            "Detailed movement.",
            UtcDate(4, 14));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateStockMovementQueryService(dbContext);
        var movement = AssertSuccess(await service.GetByIdAsync(movementId));

        Assert.Equal(movementId, movement.Id);
        Assert.Equal(seed.SecondProductId, movement.ProductId);
        Assert.Equal(seed.SecondProductName, movement.ProductName);
        Assert.Equal(seed.SecondProductSku, movement.ProductSku);
        Assert.Equal(seed.SaleOrderId, movement.OrderId);
        Assert.Equal(seed.SaleOrderNumber, movement.OrderNumber);
        Assert.Equal(StockMovementType.SaleOut, movement.Type);
        Assert.Equal(3, movement.Quantity);
        Assert.Equal("Detailed movement.", movement.Description);
        Assert.Equal(UtcDate(4, 14), movement.MovementDateUtc.UtcDateTime);
        Assert.Equal(TimeSpan.Zero, movement.MovementDateUtc.Offset);
        Assert.Empty(dbContext.ChangeTracker.Entries());

        AssertFailure(
            await service.GetByIdAsync(int.MaxValue),
            ServiceErrorCategory.NotFound,
            StockMovementQueryServiceErrorCodes.StockMovementNotFound);
    }

    [Fact]
    public async Task QueryOperations_DoNotChangeProductsOrdersOrMovements()
    {
        var seed = await SeedAsync();
        var movementId = await SeedMovementAsync(
            seed.FirstProductId,
            seed.PurchaseOrderId,
            StockMovementType.PurchaseIn,
            2,
            "Immutable audit movement.",
            UtcDate(5, 11));

        await using (var queryContext = CreateDbContext())
        {
            var service = TestServices.CreateStockMovementQueryService(queryContext);
            Assert.True((await service.GetListAsync()).IsSuccess);
            Assert.True((await service.GetByIdAsync(movementId)).IsSuccess);
            Assert.Empty(queryContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            10,
            await verificationContext.Products
                .Where(product => product.Id == seed.FirstProductId)
                .Select(product => product.StockQuantity)
                .SingleAsync());
        Assert.Equal(
            OrderStatus.Confirmed,
            await verificationContext.Orders
                .Where(order => order.Id == seed.PurchaseOrderId)
                .Select(order => order.Status)
                .SingleAsync());
        var movement = await verificationContext.StockMovements
            .SingleAsync(candidate => candidate.Id == movementId);
        Assert.Equal(2, movement.Quantity);
        Assert.Equal("Immutable audit movement.", movement.Description);
        Assert.Equal(1, await verificationContext.StockMovements.CountAsync());
    }

    private async Task<SeedData> SeedAsync()
    {
        await using var dbContext = CreateDbContext();
        var category = new Category { Name = "Stock Movement Query Category" };
        var customer = new Customer { Name = "Stock Movement Query Customer" };
        var supplier = new Supplier { CompanyName = "Stock Movement Query Supplier" };
        var firstProduct = new Product
        {
            Name = "First Movement Product",
            Sku = $"MOVEMENT-FIRST-{Guid.NewGuid():N}"[..32],
            Price = 12.50m,
            StockQuantity = 10,
            MinimumStockQuantity = 2,
            Category = category
        };
        var secondProduct = new Product
        {
            Name = "Second Movement Product",
            Sku = $"MOVEMENT-SECOND-{Guid.NewGuid():N}"[..32],
            Price = 7.25m,
            StockQuantity = 5,
            MinimumStockQuantity = 1,
            Category = category
        };
        var purchaseOrder = new Order
        {
            OrderNumber = Guid.NewGuid().ToString("N"),
            Type = OrderType.Purchase,
            Status = OrderStatus.Confirmed,
            OrderDate = UtcDate(1, 8),
            TotalAmount = 12.50m,
            Supplier = supplier,
            Items =
            [
                new OrderItem
                {
                    Product = firstProduct,
                    Quantity = 1,
                    UnitPrice = 12.50m
                }
            ]
        };
        var saleOrder = new Order
        {
            OrderNumber = Guid.NewGuid().ToString("N"),
            Type = OrderType.Sale,
            Status = OrderStatus.Confirmed,
            OrderDate = UtcDate(1, 9),
            TotalAmount = 7.25m,
            Customer = customer,
            Items =
            [
                new OrderItem
                {
                    Product = secondProduct,
                    Quantity = 1,
                    UnitPrice = 7.25m
                }
            ]
        };

        dbContext.AddRange(purchaseOrder, saleOrder);
        await dbContext.SaveChangesAsync();

        return new SeedData(
            firstProduct.Id,
            firstProduct.Name,
            firstProduct.Sku,
            secondProduct.Id,
            secondProduct.Name,
            secondProduct.Sku,
            purchaseOrder.Id,
            purchaseOrder.OrderNumber,
            saleOrder.Id,
            saleOrder.OrderNumber);
    }

    private async Task<int> SeedMovementAsync(
        int productId,
        int? orderId,
        StockMovementType type,
        int quantity,
        string description,
        DateTime movementDate)
    {
        await using var dbContext = CreateDbContext();
        var movement = new StockMovement
        {
            ProductId = productId,
            OrderId = orderId,
            Type = type,
            Quantity = quantity,
            Description = description,
            MovementDate = movementDate
        };

        dbContext.StockMovements.Add(movement);
        await dbContext.SaveChangesAsync();
        return movement.Id;
    }

    private async Task<DayBoundaryMovements> SeedDayBoundaryMovementsAsync()
    {
        var seed = await SeedAsync();
        var dayStart = new DateTime(2026, 8, 2, 0, 0, 0, DateTimeKind.Utc);
        var nextDayStart = dayStart.AddDays(1);

        Task<int> SeedAtAsync(DateTime movementDate) => SeedMovementAsync(
            seed.FirstProductId,
            seed.PurchaseOrderId,
            StockMovementType.PurchaseIn,
            1,
            "Day boundary.",
            movementDate);

        return new DayBoundaryMovements(
            await SeedAtAsync(dayStart.AddTicks(-1)),
            await SeedAtAsync(dayStart),
            await SeedAtAsync(nextDayStart.AddTicks(-1)),
            await SeedAtAsync(nextDayStart));
    }

    private sealed record DayBoundaryMovements(
        int PreviousDayLastTickId,
        int DayStartId,
        int DayLastTickId,
        int NextDayStartId);

    private static DateTime UtcDate(int day, int hour)
    {
        return new DateTime(2026, 8, day, hour, 0, 0, DateTimeKind.Utc);
    }

    private static T AssertSuccess<T>(ServiceResult<T> result)
    {
        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        return Assert.IsType<T>(result.Value);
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

    private sealed record SeedData(
        int FirstProductId,
        string FirstProductName,
        string FirstProductSku,
        int SecondProductId,
        string SecondProductName,
        string SecondProductSku,
        int PurchaseOrderId,
        string PurchaseOrderNumber,
        int SaleOrderId,
        string SaleOrderNumber);
}
