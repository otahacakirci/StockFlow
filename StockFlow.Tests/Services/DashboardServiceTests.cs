using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Dashboard;
using StockFlow.Domain.Entities;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Services;

public sealed class DashboardServiceTests : SqlServerDatabaseTestBase
{
    [Fact]
    public async Task GetAsync_WhenDatabaseIsEmpty_ReturnsSafeEmptyDashboard()
    {
        await using var dbContext = CreateDbContext();

        var dashboard = AssertSuccess(await TestServices.CreateDashboardService(dbContext).GetAsync());

        Assert.Equal(0, dashboard.TotalProductCount);
        Assert.Equal(0, dashboard.LowStockProductCount);
        Assert.Equal(0, dashboard.TotalCustomerCount);
        Assert.Equal(0, dashboard.TotalSupplierCount);
        Assert.Equal(0, dashboard.TotalOrderCount);
        Assert.Equal(0m, dashboard.ConfirmedSaleTotalAmount);
        Assert.Empty(dashboard.RecentOrders);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetAsync_WithData_ReturnsCountsAndOnlyConfirmedSaleTotal()
    {
        await SeedAsync();

        await using var dbContext = CreateDbContext();
        var dashboard = AssertSuccess(await TestServices.CreateDashboardService(dbContext).GetAsync());

        Assert.Equal(3, dashboard.TotalProductCount);
        Assert.Equal(2, dashboard.LowStockProductCount);
        Assert.Equal(2, dashboard.TotalCustomerCount);
        Assert.Equal(2, dashboard.TotalSupplierCount);
        Assert.Equal(6, dashboard.TotalOrderCount);
        Assert.Equal(180m, dashboard.ConfirmedSaleTotalAmount);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetAsync_ReturnsFiveMostRecentOrdersAcrossTypesAndStatuses()
    {
        var seed = await SeedAsync();

        await using var dbContext = CreateDbContext();
        var dashboard = AssertSuccess(await TestServices.CreateDashboardService(dbContext).GetAsync());

        var tiedOrderIds = new[] { seed.FirstTiedSaleOrderId, seed.SecondTiedSaleOrderId }
            .OrderByDescending(id => id);
        var expectedOrderIds = tiedOrderIds.Concat(
        [
            seed.PurchaseOrderId,
            seed.CancelledSaleOrderId,
            seed.DraftSaleOrderId
        ]);

        Assert.Equal(expectedOrderIds, dashboard.RecentOrders.Select(order => order.Id));
        Assert.DoesNotContain(
            dashboard.RecentOrders,
            order => order.Id == seed.OldestConfirmedSaleOrderId);

        var purchase = Assert.Single(
            dashboard.RecentOrders,
            order => order.Id == seed.PurchaseOrderId);
        Assert.Equal(OrderType.Purchase, purchase.Type);
        Assert.Equal(OrderStatus.Confirmed, purchase.Status);
        Assert.Equal(seed.SupplierName, purchase.PartyName);
        Assert.Equal(400m, purchase.TotalAmount);

        var tiedSale = Assert.Single(
            dashboard.RecentOrders,
            order => order.Id == seed.SecondTiedSaleOrderId);
        Assert.Equal(seed.SecondTiedSaleOrderNumber, tiedSale.OrderNumber);
        Assert.Equal(OrderType.Sale, tiedSale.Type);
        Assert.Equal(OrderStatus.Confirmed, tiedSale.Status);
        Assert.Equal(seed.CustomerName, tiedSale.PartyName);
        Assert.Equal(new DateTimeOffset(UtcDate(5)), tiedSale.OrderDateUtc);
        Assert.All(dashboard.RecentOrders, order =>
            Assert.Equal(TimeSpan.Zero, order.OrderDateUtc.Offset));
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetAsync_DoesNotTrackOrMutateProductsOrOrders()
    {
        var seed = await SeedAsync();

        await using (var queryContext = CreateDbContext())
        {
            Assert.True((await TestServices.CreateDashboardService(queryContext).GetAsync()).IsSuccess);
            Assert.Empty(queryContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        var stocks = await verificationContext.Products
            .AsNoTracking()
            .OrderBy(product => product.Id)
            .Select(product => product.StockQuantity)
            .ToListAsync();
        // Onaylı sipariş stok etkileri: 10 - 3 (satış) + 40 (alış) - 10 - 5 (satış) = 32.
        Assert.Equal([32, 2, 0], stocks);

        var orders = await verificationContext.Orders
            .AsNoTracking()
            .OrderBy(order => order.Id)
            .Select(order => new OrderState(order.Id, order.Status, order.TotalAmount))
            .ToListAsync();
        Assert.Equal(seed.OrderStates.OrderBy(order => order.Id), orders);
        Assert.Empty(verificationContext.ChangeTracker.Entries());
    }

    private async Task<SeedData> SeedAsync()
    {
        await using var dbContext = CreateDbContext();
        var category = NewCategory("Dashboard Category");
        var products = new[]
        {
            NewProduct(
                category,
                name: "Normal Stock Product",
                sku: $"DASH-NORMAL-{Guid.NewGuid():N}"[..32],
                price: 10m,
                stockQuantity: 10,
                minimumStockQuantity: 2),
            NewProduct(
                category,
                name: "Threshold Stock Product",
                sku: $"DASH-EQUAL-{Guid.NewGuid():N}"[..32],
                price: 2m,
                stockQuantity: 2,
                minimumStockQuantity: 2),
            NewProduct(
                category,
                name: "Zero Stock Product",
                sku: $"DASH-ZERO-{Guid.NewGuid():N}"[..32],
                price: 1m,
                stockQuantity: 0,
                minimumStockQuantity: 1)
        };
        var customer = NewCustomer("Dashboard Customer");
        var supplier = NewSupplier("Dashboard Supplier");
        dbContext.AddRange(
            products[0],
            products[1],
            products[2],
            customer,
            NewCustomer("Dashboard Count-Only Customer"),
            supplier,
            NewSupplier("Dashboard Count-Only Supplier"));
        await dbContext.SaveChangesAsync();

        // Toplamlar Domain'de Product.Price (10) x miktar olarak hesaplanır; onaylar stok etkisini sırayla uygular.
        var sale = OrderParty.Sale(customer);
        var oldestConfirmedSale = CreateOrder(sale, OrderStatus.Confirmed, UtcDate(1), products[0], 3);
        var draftSale = CreateOrder(sale, OrderStatus.Draft, UtcDate(2), products[0], 20);
        var cancelledSale = CreateOrder(sale, OrderStatus.Cancelled, UtcDate(3), products[0], 30);
        var purchase = CreateOrder(
            OrderParty.Purchase(supplier),
            OrderStatus.Confirmed,
            UtcDate(4),
            products[0],
            40);
        var firstTiedSale = CreateOrder(sale, OrderStatus.Confirmed, UtcDate(5), products[0], 10);
        var secondTiedSale = CreateOrder(sale, OrderStatus.Confirmed, UtcDate(5), products[0], 5);

        dbContext.AddRange(
            oldestConfirmedSale,
            draftSale,
            cancelledSale,
            purchase,
            firstTiedSale,
            secondTiedSale);
        await dbContext.SaveChangesAsync();

        return new SeedData(
            customer.Name,
            supplier.CompanyName,
            oldestConfirmedSale.Id,
            draftSale.Id,
            cancelledSale.Id,
            purchase.Id,
            firstTiedSale.Id,
            secondTiedSale.Id,
            secondTiedSale.OrderNumber,
            [
                new(oldestConfirmedSale.Id, oldestConfirmedSale.Status, oldestConfirmedSale.TotalAmount),
                new(draftSale.Id, draftSale.Status, draftSale.TotalAmount),
                new(cancelledSale.Id, cancelledSale.Status, cancelledSale.TotalAmount),
                new(purchase.Id, purchase.Status, purchase.TotalAmount),
                new(firstTiedSale.Id, firstTiedSale.Status, firstTiedSale.TotalAmount),
                new(secondTiedSale.Id, secondTiedSale.Status, secondTiedSale.TotalAmount)
            ]);
    }

    private static Order CreateOrder(
        OrderParty party,
        OrderStatus status,
        DateTime orderDate,
        Product product,
        int quantity)
    {
        return NewDraft(party, orderDate, (product, quantity)).WithStatus(status);
    }

    private static DateTime UtcDate(int day)
    {
        return new DateTime(2026, 8, day, 12, 0, 0, DateTimeKind.Utc);
    }

    private static T AssertSuccess<T>(ServiceResult<T> result)
    {
        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        return Assert.IsType<T>(result.Value);
    }

    private sealed record SeedData(
        string CustomerName,
        string SupplierName,
        int OldestConfirmedSaleOrderId,
        int DraftSaleOrderId,
        int CancelledSaleOrderId,
        int PurchaseOrderId,
        int FirstTiedSaleOrderId,
        int SecondTiedSaleOrderId,
        string SecondTiedSaleOrderNumber,
        IReadOnlyList<OrderState> OrderStates);

    private sealed record OrderState(
        int Id,
        OrderStatus Status,
        decimal TotalAmount);
}
