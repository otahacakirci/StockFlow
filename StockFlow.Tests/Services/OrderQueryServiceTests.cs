using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Domain.Entities;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Services;

public sealed class OrderQueryServiceTests : SqlServerDatabaseTestBase
{
    [Fact]
    public async Task GetListAsync_AppliesTypeAndStatusFiltersWithPartyAndItemProjections()
    {
        var seed = await SeedAsync();
        await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Draft,
            UtcDate(1),
            (seed.FirstProductId, 1, 12.50m));
        var confirmedSaleId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Confirmed,
            UtcDate(3),
            (seed.FirstProductId, 2, 12.50m),
            (seed.SecondProductId, 1, 7.25m));
        var purchaseId = await SeedOrderAsync(
            seed,
            OrderType.Purchase,
            OrderStatus.Draft,
            UtcDate(2),
            (seed.SecondProductId, 3, 7.25m));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateOrderQueryService(dbContext);

        var saleResult = await service.GetListAsync(new OrderListRequest
        {
            Type = OrderType.Sale,
            Status = OrderStatus.Confirmed
        });

        Assert.Equal(OrderType.Sale, saleResult.Type);
        Assert.Equal(OrderStatus.Confirmed, saleResult.Status);
        var sale = Assert.Single(saleResult.Items);
        Assert.Equal(confirmedSaleId, sale.Id);
        Assert.Equal(seed.CustomerName, sale.PartyName);
        Assert.Equal(2, sale.ItemCount);
        Assert.Equal(32, sale.OrderNumber.Length);
        Assert.Equal(32.25m, sale.TotalAmount);

        var purchaseResult = await service.GetListAsync(new OrderListRequest
        {
            Type = OrderType.Purchase,
            Status = OrderStatus.Draft
        });
        var purchase = Assert.Single(purchaseResult.Items);
        Assert.Equal(purchaseId, purchase.Id);
        Assert.Equal(seed.SupplierCompanyName, purchase.PartyName);
        Assert.Equal(1, purchase.ItemCount);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    // FR-QUERY-06 (DEC-016): sipariş numarasıyla kısmi arama veritabanında uygulanır ve diğer filtre/sayfalamayla birleşir.
    [Fact]
    public async Task GetListAsync_SearchesByOrderNumberTogetherWithFiltersAndPaging()
    {
        var seed = await SeedAsync();
        var firstSaleId = await SeedNumberedOrderAsync(
            seed, "SO-2026-00001", OrderType.Sale, OrderStatus.Draft, UtcDate(1), (seed.FirstProductId, 1, 12.50m));
        var secondSaleId = await SeedNumberedOrderAsync(
            seed, "SO-2026-00002", OrderType.Sale, OrderStatus.Confirmed, UtcDate(2), (seed.FirstProductId, 1, 12.50m));
        var purchaseId = await SeedNumberedOrderAsync(
            seed, "PO-2026-00001", OrderType.Purchase, OrderStatus.Draft, UtcDate(3), (seed.SecondProductId, 1, 7.25m));
        await SeedNumberedOrderAsync(
            seed, "SO-2025-00007", OrderType.Sale, OrderStatus.Draft, UtcDate(4), (seed.FirstProductId, 1, 12.50m));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateOrderQueryService(dbContext);

        var exact = await service.GetListAsync(new OrderListRequest { SearchTerm = "  PO-2026-00001  " });
        Assert.Equal("PO-2026-00001", exact.SearchTerm);
        Assert.Equal(purchaseId, Assert.Single(exact.Items).Id);

        var caseInsensitivePartial = await service.GetListAsync(new OrderListRequest { SearchTerm = "so-2026" });
        Assert.Equal([secondSaleId, firstSaleId], caseInsensitivePartial.Items.Select(order => order.Id));

        var withStatus = await service.GetListAsync(new OrderListRequest
        {
            SearchTerm = "2026-0000",
            Status = OrderStatus.Draft
        });
        Assert.Equal([purchaseId, firstSaleId], withStatus.Items.Select(order => order.Id));

        var paged = await service.GetListAsync(new OrderListRequest
        {
            SearchTerm = "2026",
            SortOrder = OrderSortOrder.DateAscending,
            Page = 2,
            PageSize = 2
        });
        Assert.Equal(3, paged.TotalCount);
        Assert.Equal(2, paged.TotalPages);
        Assert.Equal(purchaseId, Assert.Single(paged.Items).Id);

        var blank = await service.GetListAsync(new OrderListRequest { SearchTerm = "   " });
        Assert.Null(blank.SearchTerm);
        Assert.Equal(4, blank.TotalCount);

        var none = await service.GetListAsync(new OrderListRequest { SearchTerm = "SO-2027" });
        Assert.Empty(none.Items);
        Assert.Equal(0, none.TotalCount);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetListAsync_AppliesStableDateSortAndServerPagination()
    {
        var seed = await SeedAsync();
        var oldestId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Draft,
            UtcDate(1),
            (seed.FirstProductId, 1, 12.50m));
        var firstTiedId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Draft,
            UtcDate(3),
            (seed.FirstProductId, 1, 12.50m));
        var secondTiedId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Draft,
            UtcDate(3),
            (seed.SecondProductId, 1, 7.25m));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateOrderQueryService(dbContext);

        var descending = await service.GetListAsync(new OrderListRequest
        {
            Page = 1,
            PageSize = 2
        });

        Assert.Equal(OrderSortOrder.DateDescending, descending.SortOrder);
        Assert.Equal(3, descending.TotalCount);
        Assert.Equal(2, descending.TotalPages);
        Assert.Equal([secondTiedId, firstTiedId], descending.Items.Select(order => order.Id));

        var ascendingSecondPage = await service.GetListAsync(new OrderListRequest
        {
            SortOrder = OrderSortOrder.DateAscending,
            Page = 2,
            PageSize = 2
        });

        Assert.Equal(OrderSortOrder.DateAscending, ascendingSecondPage.SortOrder);
        Assert.Equal(2, ascendingSecondPage.Page);
        Assert.Equal(secondTiedId, Assert.Single(ascendingSecondPage.Items).Id);
        Assert.Equal(oldestId, (await service.GetListAsync(new OrderListRequest
        {
            SortOrder = OrderSortOrder.DateAscending,
            PageSize = 1
        })).Items.Single().Id);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetListAsync_NormalizesInvalidValuesAndHandlesEmptyResults()
    {
        var seed = await SeedAsync();
        var olderId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Draft,
            UtcDate(1),
            (seed.FirstProductId, 1, 12.50m));
        var newerId = await SeedOrderAsync(
            seed,
            OrderType.Purchase,
            OrderStatus.Confirmed,
            UtcDate(2),
            (seed.SecondProductId, 1, 7.25m));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateOrderQueryService(dbContext);

        var normalized = await service.GetListAsync(new OrderListRequest
        {
            Type = (OrderType)int.MaxValue,
            Status = (OrderStatus)int.MaxValue,
            SortOrder = (OrderSortOrder)int.MaxValue,
            Page = int.MaxValue,
            PageSize = int.MaxValue
        });

        Assert.Null(normalized.Type);
        Assert.Null(normalized.Status);
        Assert.Equal(OrderSortOrder.DateDescending, normalized.SortOrder);
        Assert.Equal(1, normalized.Page);
        Assert.Equal(100, normalized.PageSize);
        Assert.Equal([newerId, olderId], normalized.Items.Select(order => order.Id));

        var empty = await service.GetListAsync(new OrderListRequest
        {
            Type = OrderType.Purchase,
            Status = OrderStatus.Cancelled,
            Page = -1,
            PageSize = 0
        });

        Assert.Equal(OrderType.Purchase, empty.Type);
        Assert.Equal(OrderStatus.Cancelled, empty.Status);
        Assert.Equal(1, empty.Page);
        Assert.Equal(20, empty.PageSize);
        Assert.Equal(0, empty.TotalCount);
        Assert.Equal(0, empty.TotalPages);
        Assert.Empty(empty.Items);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsSaleAndPurchaseDetailsWithProductSnapshotsAndNotFound()
    {
        var seed = await SeedAsync();
        var saleId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Draft,
            UtcDate(1),
            (seed.FirstProductId, 2, 12.50m),
            (seed.SecondProductId, 3, 7.25m));
        var purchaseId = await SeedOrderAsync(
            seed,
            OrderType.Purchase,
            OrderStatus.Confirmed,
            UtcDate(2),
            (seed.SecondProductId, 4, 7.25m));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateOrderQueryService(dbContext);

        var sale = AssertSuccess(await service.GetByIdAsync(saleId));
        Assert.Equal(seed.CustomerId, sale.CustomerId);
        Assert.Equal(seed.CustomerName, sale.CustomerName);
        Assert.Null(sale.SupplierId);
        Assert.Null(sale.SupplierCompanyName);
        Assert.Equal(46.75m, sale.TotalAmount);
        Assert.Equal(2, sale.Items.Count);
        var firstItem = sale.Items.Single(item => item.ProductId == seed.FirstProductId);
        Assert.Equal(seed.FirstProductName, firstItem.ProductName);
        Assert.Equal(seed.FirstProductSku, firstItem.ProductSku);
        Assert.Equal(2, firstItem.Quantity);
        Assert.Equal(12.50m, firstItem.UnitPrice);
        Assert.Equal(25.00m, firstItem.LineTotal);

        var purchase = AssertSuccess(await service.GetByIdAsync(purchaseId));
        Assert.Null(purchase.CustomerId);
        Assert.Null(purchase.CustomerName);
        Assert.Equal(seed.SupplierId, purchase.SupplierId);
        Assert.Equal(seed.SupplierCompanyName, purchase.SupplierCompanyName);
        Assert.Equal(29.00m, Assert.Single(purchase.Items).LineTotal);
        Assert.Empty(dbContext.ChangeTracker.Entries());

        AssertFailure(
            await service.GetByIdAsync(int.MaxValue),
            ServiceErrorCategory.NotFound,
            OrderServiceErrorCodes.OrderNotFound);
    }

    [Fact]
    public async Task GetDraftForEditAsync_ReturnsCurrentPartyAndProductDataAndNotFound()
    {
        var seed = await SeedAsync();
        var orderId = await SeedOrderAsync(
            seed,
            OrderType.Purchase,
            OrderStatus.Draft,
            UtcDate(2),
            (seed.FirstProductId, 3, 11.00m),
            (seed.SecondProductId, 2, 7.25m));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateOrderQueryService(dbContext);
        var editModel = AssertSuccess(await service.GetDraftForEditAsync(orderId));

        Assert.Equal(orderId, editModel.Id);
        Assert.Equal(new DateTimeOffset(UtcDate(2)), editModel.OrderDateUtc);
        Assert.Equal(OrderType.Purchase, editModel.Type);
        Assert.Null(editModel.CustomerId);
        Assert.Equal(seed.SupplierId, editModel.SupplierId);
        Assert.Equal(47.50m, editModel.TotalAmount);
        Assert.Equal(2, editModel.Items.Count);
        var firstItem = editModel.Items.Single(item => item.ProductId == seed.FirstProductId);
        Assert.Equal(seed.FirstProductName, firstItem.ProductName);
        Assert.Equal(seed.FirstProductSku, firstItem.ProductSku);
        Assert.Equal(3, firstItem.Quantity);
        Assert.Equal(11.00m, firstItem.UnitPrice);
        Assert.Empty(dbContext.ChangeTracker.Entries());

        AssertFailure(
            await service.GetDraftForEditAsync(int.MaxValue),
            ServiceErrorCategory.NotFound,
            OrderServiceErrorCodes.OrderNotFound);
    }

    [Theory]
    [InlineData(OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task GetDraftForEditAsync_WhenOrderIsTerminal_ReturnsBusinessRule(
        OrderStatus status)
    {
        var seed = await SeedAsync();
        var orderId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            status,
            UtcDate(1),
            (seed.FirstProductId, 1, 12.50m));

        await using var dbContext = CreateDbContext();
        var result = await TestServices.CreateOrderQueryService(dbContext).GetDraftForEditAsync(orderId);

        AssertFailure(
            result,
            ServiceErrorCategory.BusinessRule,
            OrderServiceErrorCodes.OrderNotDraft);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task OrderOutputModels_ExposeStoredInstantAsUtcOffset()
    {
        var seed = await SeedAsync();
        var lastTickOfDay = new DateTime(2026, 8, 3, 0, 0, 0, DateTimeKind.Utc).AddTicks(-1);
        var orderId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Draft,
            lastTickOfDay,
            (seed.FirstProductId, 1, 12.50m));

        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateOrderQueryService(dbContext);
        var listed = Assert.Single((await service.GetListAsync()).Items);
        var detail = AssertSuccess(await service.GetByIdAsync(orderId));
        var editModel = AssertSuccess(await service.GetDraftForEditAsync(orderId));

        Assert.All(
            [listed.OrderDateUtc, detail.OrderDateUtc, editModel.OrderDateUtc],
            orderDate =>
            {
                Assert.Equal(TimeSpan.Zero, orderDate.Offset);
                Assert.Equal(lastTickOfDay.Ticks, orderDate.Ticks);
            });
    }

    [Fact]
    public async Task GetDraftFormOptionsAsync_ReturnsSortedUnpagedProjectionsWithoutTracking()
    {
        await using (var seedContext = CreateDbContext())
        {
            var category = NewCategory("Options");
            seedContext.AddRange(
                NewCustomer("Beta", email: "private@example.com", phone: "+90 555 100 0000", address: "Private address"),
                NewCustomer("Alpha"),
                NewSupplier("Beta Supply", email: "private@example.com", phone: "+90 555 100 0000", address: "Private address"),
                NewSupplier("Alpha Supply"),
                NewProduct(category, name: "Beta", sku: "SKU-B"),
                NewProduct(category, name: "Alpha", sku: "SKU-2"),
                NewProduct(category, name: "Alpha", sku: "SKU-1"));
            await seedContext.SaveChangesAsync();
        }

        await using var dbContext = CreateDbContext();
        var options = await TestServices.CreateOrderQueryService(dbContext).GetDraftFormOptionsAsync();

        Assert.Equal(["Alpha", "Beta"], options.Customers.Select(option => option.Name));
        Assert.Equal(["Alpha Supply", "Beta Supply"], options.Suppliers.Select(option => option.CompanyName));
        Assert.Equal(["Alpha", "Alpha", "Beta"], options.Products.Select(option => option.Name));
        Assert.Equal(["SKU-1", "SKU-2", "SKU-B"], options.Products.Select(option => option.Sku));
        Assert.All(options.Customers, option => Assert.True(option.Id > 0));
        Assert.All(options.Suppliers, option => Assert.True(option.Id > 0));
        Assert.All(options.Products, option => Assert.True(option.Id > 0));
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task QueryOperations_DoNotChangeOrdersStockOrMovements()
    {
        var seed = await SeedAsync();
        var draftId = await SeedOrderAsync(
            seed,
            OrderType.Sale,
            OrderStatus.Draft,
            UtcDate(1),
            (seed.FirstProductId, 1, 12.50m));
        var confirmedId = await SeedOrderAsync(
            seed,
            OrderType.Purchase,
            OrderStatus.Confirmed,
            UtcDate(2),
            (seed.SecondProductId, 2, 7.25m));

        await using (var queryContext = CreateDbContext())
        {
            var service = TestServices.CreateOrderQueryService(queryContext);
            Assert.NotEmpty((await service.GetListAsync()).Items);
            Assert.True((await service.GetByIdAsync(confirmedId)).IsSuccess);
            Assert.True((await service.GetDraftForEditAsync(draftId)).IsSuccess);
            Assert.Empty(queryContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            OrderStatus.Draft,
            await verificationContext.Orders
                .Where(order => order.Id == draftId)
                .Select(order => order.Status)
                .SingleAsync());
        Assert.Equal(
            OrderStatus.Confirmed,
            await verificationContext.Orders
                .Where(order => order.Id == confirmedId)
                .Select(order => order.Status)
                .SingleAsync());
        Assert.Equal(
            10,
            await verificationContext.Products
                .Where(product => product.Id == seed.FirstProductId)
                .Select(product => product.StockQuantity)
                .SingleAsync());
        // İkinci ürün: açılış 5 + onaylı alış 2. Hareketler: iki açılış + bir PurchaseIn.
        Assert.Equal(
            7,
            await verificationContext.Products
                .Where(product => product.Id == seed.SecondProductId)
                .Select(product => product.StockQuantity)
                .SingleAsync());
        Assert.Equal(3, await verificationContext.StockMovements.CountAsync());
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);
    }

    private async Task<SeedData> SeedAsync()
    {
        await using var dbContext = CreateDbContext();
        var category = NewCategory("Order Query Category");
        var customer = NewCustomer("Order Query Customer");
        var supplier = NewSupplier("Order Query Supplier");
        var firstProduct = NewProduct(
            category,
            name: "First Query Product",
            sku: $"QUERY-FIRST-{Guid.NewGuid():N}"[..32],
            price: 12.50m,
            stockQuantity: 10,
            minimumStockQuantity: 2);
        var secondProduct = NewProduct(
            category,
            name: "Second Query Product",
            sku: $"QUERY-SECOND-{Guid.NewGuid():N}"[..32],
            price: 7.25m,
            stockQuantity: 5,
            minimumStockQuantity: 1);

        dbContext.AddRange(customer, supplier, firstProduct, secondProduct);
        await dbContext.SaveChangesAsync();

        return new SeedData(
            customer.Id,
            customer.Name,
            supplier.Id,
            supplier.CompanyName,
            firstProduct.Id,
            firstProduct.Name,
            firstProduct.Sku,
            secondProduct.Id);
    }

    private Task<int> SeedOrderAsync(
        SeedData seed,
        OrderType type,
        OrderStatus status,
        DateTime orderDate,
        params (int ProductId, int Quantity, decimal UnitPrice)[] items)
    {
        return SeedNumberedOrderAsync(seed, Guid.NewGuid().ToString("N"), type, status, orderDate, items);
    }

    private async Task<int> SeedNumberedOrderAsync(
        SeedData seed,
        string orderNumber,
        OrderType type,
        OrderStatus status,
        DateTime orderDate,
        params (int ProductId, int Quantity, decimal UnitPrice)[] items)
    {
        await using var dbContext = CreateDbContext();
        var productIds = items.Select(item => item.ProductId).ToList();
        var products = await dbContext.Products
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id);
        var party = type == OrderType.Sale
            ? OrderParty.Sale(await dbContext.Customers.SingleAsync(customer => customer.Id == seed.CustomerId))
            : OrderParty.Purchase(await dbContext.Suppliers.SingleAsync(supplier => supplier.Id == seed.SupplierId));
        var order = NewDraftWithSnapshots(
                party,
                orderDate,
                orderNumber,
                items.Select(item => (products[item.ProductId], item.Quantity, item.UnitPrice)).ToArray())
            .WithStatus(status);

        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();
        return order.Id;
    }

    private static DateTime UtcDate(int day)
    {
        return new DateTime(2026, 8, day, 9, 30, 0, DateTimeKind.Utc);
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
        int CustomerId,
        string CustomerName,
        int SupplierId,
        string SupplierCompanyName,
        int FirstProductId,
        string FirstProductName,
        string FirstProductSku,
        int SecondProductId);
}
