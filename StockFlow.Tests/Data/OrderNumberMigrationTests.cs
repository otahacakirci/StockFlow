using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Infrastructure.Identity;
using StockFlow.Tests.Infrastructure;
using StockFlow.Web.Services.Orders;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Tests.Data;

/// <summary>
/// DEC-016 geçişini gerçek eski şemadan veriyle kanıtlar: GUID numaralı siparişler tür + yıl içinde tarih sırasıyla
/// yeniden numaralanır, hareket açıklamaları güncellenir ve sayaçlar son değerle tohumlanır.
/// </summary>
public sealed class OrderNumberMigrationTests : SqlServerDatabaseTestBase
{
    private const string PreviousMigration = "20261202183125_ExpandStockMovementLedger";
    private const string OrderNumberMigration = "20261203085946_SequentialOrderNumbers";
    private const string LegacySaleA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string LegacySaleB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string LegacySale2025 = "cccccccccccccccccccccccccccccccc";
    private const string LegacyPurchase = "dddddddddddddddddddddddddddddddd";
    private const string LegacySaleSameTime = "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee";

    [Fact]
    public async Task Migration_RenumbersLegacyOrdersPerTypeAndYearAndSeedsCounters()
    {
        await MigrateToAsync(PreviousMigration);
        await ExecuteSqlAsync(
            $"""
            DECLARE @categoryId int, @supplierId int, @customerId int, @productId int;
            DECLARE @saleA int, @purchase int;

            INSERT INTO [Categories] ([Name]) VALUES (N'Legacy');
            SET @categoryId = SCOPE_IDENTITY();
            INSERT INTO [Suppliers] ([CompanyName]) VALUES (N'Legacy Supplier');
            SET @supplierId = SCOPE_IDENTITY();
            INSERT INTO [Customers] ([Name]) VALUES (N'Legacy Customer');
            SET @customerId = SCOPE_IDENTITY();
            INSERT INTO [Products] ([Name], [Sku], [Price], [StockQuantity], [MinimumStockQuantity], [CategoryId])
            VALUES (N'Legacy Product', N'LEGACY-NUM', 1.00, 4, 0, @categoryId);
            SET @productId = SCOPE_IDENTITY();

            -- Eklenme sırası tarih sırasından farklıdır; numaralama (OrderDate, Id) sırasını izlemelidir.
            INSERT INTO [Orders] ([OrderNumber], [Type], [Status], [OrderDate], [TotalAmount], [CustomerId])
            VALUES (N'{LegacySaleB}', 1, 1, '2026-03-10T09:00:00', 1.00, @customerId);
            INSERT INTO [Orders] ([OrderNumber], [Type], [Status], [OrderDate], [TotalAmount], [CustomerId])
            VALUES (N'{LegacySaleA}', 1, 2, '2026-02-01T09:00:00', 1.00, @customerId);
            SET @saleA = SCOPE_IDENTITY();
            INSERT INTO [Orders] ([OrderNumber], [Type], [Status], [OrderDate], [TotalAmount], [CustomerId])
            VALUES (N'{LegacySaleSameTime}', 1, 3, '2026-03-10T09:00:00', 1.00, @customerId);
            INSERT INTO [Orders] ([OrderNumber], [Type], [Status], [OrderDate], [TotalAmount], [CustomerId])
            VALUES (N'{LegacySale2025}', 1, 1, '2025-12-31T23:59:59', 1.00, @customerId);
            INSERT INTO [Orders] ([OrderNumber], [Type], [Status], [OrderDate], [TotalAmount], [SupplierId])
            VALUES (N'{LegacyPurchase}', 2, 2, '2026-01-15T09:00:00', 5.00, @supplierId);
            SET @purchase = SCOPE_IDENTITY();

            INSERT INTO [StockMovements] ([OrderId], [ProductId], [Type], [Quantity], [Description], [MovementDate])
            VALUES (@purchase, @productId, 1, 5, N'Sipariş {LegacyPurchase}: satın alma stok girişi.', '2026-01-15T11:00:00'),
                   (@saleA, @productId, 2, 1, N'Sipariş {LegacySaleA}: satış stok çıkışı.', '2026-02-01T11:00:00');
            """);

        await MigrateToAsync(OrderNumberMigration);

        await using (var verification = CreateDbContext())
        {
            Assert.Equal(OrderNumberMigration, (await verification.Database.GetAppliedMigrationsAsync()).Last());

            var orders = await verification.Orders
                .AsNoTracking()
                .OrderBy(order => order.Id)
                .Select(order => new { order.Id, order.OrderNumber })
                .ToListAsync();
            var numbersByInsertOrder = orders.Select(order => order.OrderNumber).ToList();
            Assert.Equal(
                ["SO-2026-00002", "SO-2026-00001", "SO-2026-00003", "SO-2025-00001", "PO-2026-00001"],
                numbersByInsertOrder);

            var descriptions = await verification.StockMovements
                .AsNoTracking()
                .OrderBy(movement => movement.Id)
                .Select(movement => movement.Description)
                .ToListAsync();
            Assert.Equal(
                ["Sipariş PO-2026-00001: satın alma stok girişi.", "Sipariş SO-2026-00001: satış stok çıkışı."],
                descriptions);

            var counters = await verification.OrderNumberCounters
                .AsNoTracking()
                .OrderBy(counter => counter.Type)
                .ThenBy(counter => counter.Year)
                .Select(counter => new { counter.Type, counter.Year, counter.LastValue })
                .ToListAsync();
            Assert.Equal(
                [
                    new { Type = OrderType.Sale, Year = 2025, LastValue = 1 },
                    new { Type = OrderType.Sale, Year = 2026, LastValue = 3 },
                    new { Type = OrderType.Purchase, Year = 2026, LastValue = 1 }
                ],
                counters);
        }

        // Yeni Draft, tohumlanan sayaçtan devam eder.
        await using var dbContext = CreateDbContext();
        var customerId = await dbContext.Customers.Select(customer => customer.Id).SingleAsync();
        var productId = await dbContext.Products.Select(product => product.Id).SingleAsync();
        var creatorId = await CreateCreatorAsync(dbContext);
        var service = new OrderService(
            dbContext,
            NullLogger<OrderService>.Instance,
            new TestTimeProvider(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero)),
            new OrderStockConfirmationPlanner());

        var result = await service.CreateDraftAsync(
            new OrderDraftInputModel
            {
                Type = OrderType.Sale,
                CustomerId = customerId,
                Items = [new OrderItemInputModel { ProductId = productId, Quantity = 1 }]
            },
            creatorId);

        Assert.True(result.IsSuccess);
        Assert.Equal("SO-2026-00004", result.Value!.OrderNumber);
    }

    [Fact]
    public async Task Migration_WithoutLegacyOrders_CreatesEmptyCounterTable()
    {
        await MigrateToAsync(PreviousMigration);

        await MigrateToAsync(OrderNumberMigration);

        await using var verification = CreateDbContext();
        Assert.False(await verification.OrderNumberCounters.AnyAsync());
    }

    private async Task MigrateToAsync(string targetMigration)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.GetService<IMigrator>().MigrateAsync(targetMigration);
    }

    private async Task ExecuteSqlAsync(string sql)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task<string> CreateCreatorAsync(ApplicationDbContext dbContext)
    {
        var user = new ApplicationUser
        {
            UserName = "order-number-migration@example.com",
            NormalizedUserName = "ORDER-NUMBER-MIGRATION@EXAMPLE.COM",
            Email = "order-number-migration@example.com",
            NormalizedEmail = "ORDER-NUMBER-MIGRATION@EXAMPLE.COM",
            SecurityStamp = Guid.NewGuid().ToString("N")
        };
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user.Id;
    }
}
