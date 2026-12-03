using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StockFlow.Application.Common;
using StockFlow.Application.Security;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Infrastructure.Identity;
using StockFlow.Infrastructure.Options;
using StockFlow.Tests.Infrastructure;
using StockFlow.Web.Services.Dashboard;
using StockFlow.Web.Services.Orders;
using StockFlow.Web.Services.Products;
using StockFlow.Web.Services.StockMovements;
using StockFlow.Web.ViewModels.Orders;
using StockFlow.Web.ViewModels.Products;
using StockFlow.Web.ViewModels.StockMovements;

namespace StockFlow.Tests.Data;

public sealed class DemoDataSeederTests : SqlServerDatabaseTestBase
{
    // Faz 1 kabul kapısı (FR-STOCK-08, AC-14): demo seed + gerçek Service onayları + açılış stoklu yeni ürünler
    // sonrasında her ürünün hareket net toplamı mevcut stoğa eşittir.
    [Fact]
    public async Task StockLedger_AfterDemoSeedOrderConfirmationsAndProductCreation_NetMovementsEqualStockForEveryProduct()
    {
        await SeedIdentityUsersAsync();
        Assert.Equal(DemoDataSeedOutcome.Seeded, await RunSeederAsync(enabled: true, Environments.Development));

        await using (var seededContext = CreateDbContext())
        {
            await StockLedgerAssertions.AssertLedgerMatchesStockAsync(seededContext);
        }

        List<(int Id, OrderType Type)> draftOrders;
        await using (var queryContext = CreateDbContext())
        {
            draftOrders = (await queryContext.Orders
                .AsNoTracking()
                .Where(order => order.Status == OrderStatus.Draft)
                .OrderBy(order => order.OrderDate)
                .ThenBy(order => order.Id)
                .Select(order => new { order.Id, order.Type })
                .ToListAsync())
                .Select(order => (order.Id, order.Type))
                .ToList();
        }

        Assert.Contains(draftOrders, order => order.Type == OrderType.Sale);
        Assert.Contains(draftOrders, order => order.Type == OrderType.Purchase);
        foreach (var draftOrder in draftOrders)
        {
            await using var confirmContext = CreateDbContext();
            var orderService = new OrderService(
                confirmContext,
                NullLogger<OrderService>.Instance,
                TimeProvider.System,
                new OrderStockConfirmationPlanner());
            var confirmed = AssertSuccess(await orderService.ConfirmDraftAsync(draftOrder.Id));
            Assert.Equal(OrderStatus.Confirmed, confirmed.Status);
        }

        int categoryId;
        await using (var categoryContext = CreateDbContext())
        {
            categoryId = await categoryContext.Categories.Select(category => category.Id).FirstAsync();
        }

        foreach (var (sku, openingStock) in new[] { ("LEDGER-OPEN-12", 12), ("LEDGER-OPEN-0", 0) })
        {
            await using var productContext = CreateDbContext();
            var productService = new ProductService(
                productContext,
                TimeProvider.System,
                NullLogger<ProductService>.Instance);
            AssertSuccess(await productService.CreateAsync(new ProductCreateInputModel
            {
                Name = $"Defter ürünü {sku}",
                Sku = sku,
                Price = 10.00m,
                StockQuantity = openingStock,
                MinimumStockQuantity = 0,
                CategoryId = categoryId
            }));
        }

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            DemoDataCatalog.ExpectedProductCount + 2,
            await verificationContext.Products.CountAsync());
        Assert.False(await verificationContext.Orders.AnyAsync(order => order.Status == OrderStatus.Draft));
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);
    }

    [Fact]
    public async Task SeedAsync_DevelopmentEmptyDomain_CreatesConsistentDemoData()
    {
        var creatorUserIds = await SeedIdentityUsersAsync();

        var outcome = await RunSeederAsync(enabled: true, Environments.Development);

        Assert.Equal(DemoDataSeedOutcome.Seeded, outcome);

        await using var dbContext = CreateDbContext();
        Assert.Equal(DemoDataCatalog.ExpectedCategoryCount, await dbContext.Categories.CountAsync());
        Assert.Equal(DemoDataCatalog.ExpectedProductCount, await dbContext.Products.CountAsync());
        Assert.Equal(DemoDataCatalog.ExpectedCustomerCount, await dbContext.Customers.CountAsync());
        Assert.Equal(DemoDataCatalog.ExpectedSupplierCount, await dbContext.Suppliers.CountAsync());
        Assert.Equal(DemoDataCatalog.ExpectedOrderCount, await dbContext.Orders.CountAsync());
        Assert.Equal(DemoDataCatalog.ExpectedOrderItemCount, await dbContext.OrderItems.CountAsync());
        Assert.Equal(DemoDataCatalog.ExpectedStockMovementCount, await dbContext.StockMovements.CountAsync());

        Assert.Equal(14, await dbContext.Orders.CountAsync(order => order.Type == OrderType.Sale));
        Assert.Equal(10, await dbContext.Orders.CountAsync(order => order.Type == OrderType.Purchase));
        Assert.Equal(12, await dbContext.Orders.CountAsync(order => order.Status == OrderStatus.Confirmed));
        Assert.Equal(7, await dbContext.Orders.CountAsync(order => order.Status == OrderStatus.Draft));
        Assert.Equal(5, await dbContext.Orders.CountAsync(order => order.Status == OrderStatus.Cancelled));

        var products = await dbContext.Products.AsNoTracking().ToListAsync();
        var productsById = products.ToDictionary(product => product.Id);
        var orders = await dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.StockMovements)
            .OrderBy(order => order.OrderDate)
            .ToListAsync();
        var movements = await dbContext.StockMovements.AsNoTracking().ToListAsync();

        Assert.All(orders, order =>
        {
            Assert.Contains(order.CreatedByUserId, creatorUserIds);
            Assert.NotEmpty(order.Items);
            Assert.Equal(order.Items.Count, order.Items.Select(item => item.ProductId).Distinct().Count());
            Assert.Equal(
                order.Items.Sum(item => item.Quantity * item.UnitPrice),
                order.TotalAmount);

            if (order.Type == OrderType.Sale)
            {
                Assert.NotNull(order.CustomerId);
                Assert.Null(order.SupplierId);
            }
            else
            {
                Assert.Null(order.CustomerId);
                Assert.NotNull(order.SupplierId);
            }

            Assert.All(order.Items, item =>
            {
                Assert.True(item.Quantity > 0);
                Assert.Equal(productsById[item.ProductId].Price, item.UnitPrice);
            });

            if (order.Status == OrderStatus.Confirmed)
            {
                var expectedMovementType = order.Type == OrderType.Purchase
                    ? StockMovementType.PurchaseIn
                    : StockMovementType.SaleOut;
                Assert.Equal(order.Items.Count, order.StockMovements.Count);

                foreach (var item in order.Items)
                {
                    var movement = Assert.Single(
                        order.StockMovements,
                        candidate => candidate.ProductId == item.ProductId);
                    Assert.Equal(expectedMovementType, movement.Type);
                    Assert.Equal(item.Quantity, movement.Quantity);
                    Assert.True(movement.Quantity > 0);
                }
            }
            else
            {
                Assert.Empty(order.StockMovements);
            }
        });

        var openingStocks = DemoDataCatalog.GetOpeningStockQuantities();
        foreach (var product in products)
        {
            var opening = Assert.Single(
                movements,
                movement => movement.ProductId == product.Id
                    && movement.Type == StockMovementType.OpeningBalance);
            Assert.Null(opening.OrderId);
            Assert.Equal(openingStocks[product.Sku], opening.Quantity);
            Assert.Equal(DemoDataCatalog.OpeningBalanceDate, opening.MovementDate);
            Assert.True(product.StockQuantity >= 0);
        }

        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(dbContext);

        Assert.Equal(
            DemoDataCatalog.ExpectedLowStockProductCount,
            products.Count(product => product.StockQuantity <= product.MinimumStockQuantity));
        Assert.Equal(new DateTime(2026, 6, 2, 9, 0, 0, DateTimeKind.Utc), orders.First().OrderDate);
        Assert.Equal(new DateTime(2026, 8, 30, 9, 0, 0, DateTimeKind.Utc), orders.Last().OrderDate);

        var customers = await dbContext.Customers.AsNoTracking().ToListAsync();
        Assert.All(customers, customer =>
        {
            Assert.EndsWith("@example.com", customer.Email, StringComparison.Ordinal);
            Assert.Contains("000", customer.Phone, StringComparison.Ordinal);
            Assert.Contains("Kurgusal", customer.Address, StringComparison.Ordinal);
        });
        var suppliers = await dbContext.Suppliers.AsNoTracking().ToListAsync();
        Assert.All(suppliers, supplier =>
        {
            Assert.EndsWith("@example.org", supplier.Email, StringComparison.Ordinal);
            Assert.Contains("000", supplier.Phone, StringComparison.Ordinal);
            Assert.Contains("Kurgusal", supplier.Address, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task SeedAsync_WhenRunTwice_DoesNotDuplicateOrChangeData()
    {
        await SeedIdentityUsersAsync();
        Assert.Equal(
            DemoDataSeedOutcome.Seeded,
            await RunSeederAsync(enabled: true, Environments.Development));

        DemoCounts beforeCounts;
        IReadOnlyDictionary<string, int> beforeStocks;
        await using (var dbContext = CreateDbContext())
        {
            beforeCounts = await ReadCountsAsync(dbContext);
            beforeStocks = await dbContext.Products
                .AsNoTracking()
                .ToDictionaryAsync(product => product.Sku, product => product.StockQuantity);
        }

        Assert.Equal(
            DemoDataSeedOutcome.ExistingDomainData,
            await RunSeederAsync(enabled: true, Environments.Development));

        await using var verificationContext = CreateDbContext();
        Assert.Equal(beforeCounts, await ReadCountsAsync(verificationContext));
        var afterStocks = await verificationContext.Products
            .AsNoTracking()
            .ToDictionaryAsync(product => product.Sku, product => product.StockQuantity);
        Assert.Equal(beforeStocks.OrderBy(pair => pair.Key), afterStocks.OrderBy(pair => pair.Key));
    }

    // DEC-016: demo numaraları uygulamanın biçimindedir ve sayaçlar son değerle yazılır; seed sonrası ilk Draft sırayı sürdürür.
    [Fact]
    public async Task SeedAsync_WritesOrderNumberCountersSoNewDraftsContinueSequence()
    {
        var creatorUserIds = await SeedIdentityUsersAsync();
        Assert.Equal(DemoDataSeedOutcome.Seeded, await RunSeederAsync(enabled: true, Environments.Development));

        int customerId;
        int supplierId;
        int productId;
        await using (var seededContext = CreateDbContext())
        {
            var counters = await seededContext.OrderNumberCounters
                .AsNoTracking()
                .OrderBy(counter => counter.Type)
                .Select(counter => new { counter.Type, counter.Year, counter.LastValue })
                .ToListAsync();
            Assert.Equal(
                [new { Type = OrderType.Sale, Year = 2026, LastValue = 14 }, new { Type = OrderType.Purchase, Year = 2026, LastValue = 10 }],
                counters);
            Assert.True(await seededContext.Orders.AllAsync(order =>
                order.OrderNumber.StartsWith("SO-2026-") || order.OrderNumber.StartsWith("PO-2026-")));

            customerId = await seededContext.Customers.Select(customer => customer.Id).FirstAsync();
            supplierId = await seededContext.Suppliers.Select(supplier => supplier.Id).FirstAsync();
            productId = await seededContext.Products.Select(product => product.Id).FirstAsync();
        }

        var numbers = new List<string>();
        foreach (var (type, customer, supplier) in new[]
                 {
                     (OrderType.Sale, (int?)customerId, (int?)null),
                     (OrderType.Purchase, null, supplierId)
                 })
        {
            await using var orderContext = CreateDbContext();
            var orderService = new OrderService(
                orderContext,
                NullLogger<OrderService>.Instance,
                new TestTimeProvider(new DateTimeOffset(2026, 9, 1, 9, 0, 0, TimeSpan.Zero)),
                new OrderStockConfirmationPlanner());
            var created = AssertSuccess(await orderService.CreateDraftAsync(
                new OrderDraftInputModel
                {
                    Type = type,
                    CustomerId = customer,
                    SupplierId = supplier,
                    Items = [new OrderItemInputModel { ProductId = productId, Quantity = 1 }]
                },
                creatorUserIds.First()));
            numbers.Add(created.OrderNumber);
        }

        Assert.Equal(["SO-2026-00015", "PO-2026-00011"], numbers);
    }

    [Fact]
    public async Task SeedAsync_WhenOnlyOrderNumberCounterExists_SkipsWithoutChangingIt()
    {
        await SeedIdentityUsersAsync();
        await using (var setupContext = CreateDbContext())
        {
            setupContext.OrderNumberCounters.Add(new OrderNumberCounter
            {
                Type = OrderType.Sale,
                Year = 2026,
                LastValue = 3
            });
            await setupContext.SaveChangesAsync();
        }

        Assert.Equal(
            DemoDataSeedOutcome.ExistingDomainData,
            await RunSeederAsync(enabled: true, Environments.Development));

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            DemoCounts.Empty with { OrderNumberCounters = 1 },
            await ReadCountsAsync(verificationContext));
        Assert.Equal(3, await verificationContext.OrderNumberCounters.Select(counter => counter.LastValue).SingleAsync());
    }

    [Fact]
    public async Task SeedAsync_WhenDomainDataExists_PreservesItAndWritesSafeSkipLog()
    {
        await SeedIdentityUsersAsync();
        await using (var setupContext = CreateDbContext())
        {
            setupContext.Categories.Add(new Category { Name = "Kullanıcı Kategorisi" });
            await setupContext.SaveChangesAsync();
        }

        var logger = new ListLogger<DemoDataSeeder>();
        var outcome = await RunSeederAsync(
            enabled: true,
            Environments.Development,
            logger);

        Assert.Equal(DemoDataSeedOutcome.ExistingDomainData, outcome);
        Assert.Contains(
            logger.Messages,
            message => message.Contains("mevcut domain verisi", StringComparison.Ordinal));

        await using var verificationContext = CreateDbContext();
        Assert.Equal(["Kullanıcı Kategorisi"], await verificationContext.Categories
            .AsNoTracking()
            .Select(category => category.Name)
            .ToListAsync());
        Assert.Equal(
            DemoCounts.Empty with { Categories = 1 },
            await ReadCountsAsync(verificationContext));
    }

    [Fact]
    public async Task SeedAsync_CreatesEnoughDataForDashboardFiltersAndPaging()
    {
        await SeedIdentityUsersAsync();
        Assert.Equal(
            DemoDataSeedOutcome.Seeded,
            await RunSeederAsync(enabled: true, Environments.Development));

        await using var dbContext = CreateDbContext();
        var dashboard = AssertSuccess(await new DashboardService(dbContext).GetAsync());
        Assert.Equal(DemoDataCatalog.ExpectedProductCount, dashboard.TotalProductCount);
        Assert.Equal(DemoDataCatalog.ExpectedLowStockProductCount, dashboard.LowStockProductCount);
        Assert.Equal(DemoDataCatalog.ExpectedCustomerCount, dashboard.TotalCustomerCount);
        Assert.Equal(DemoDataCatalog.ExpectedSupplierCount, dashboard.TotalSupplierCount);
        Assert.Equal(DemoDataCatalog.ExpectedOrderCount, dashboard.TotalOrderCount);
        Assert.True(dashboard.ConfirmedSaleTotalAmount > 0);
        Assert.Equal(5, dashboard.RecentOrders.Count);

        var productService = new ProductService(
            dbContext,
            TimeProvider.System,
            NullLogger<ProductService>.Instance);
        var products = AssertSuccess(await productService.GetListAsync());
        Assert.Equal(2, products.TotalPages);
        Assert.Equal(DemoDataCatalog.ExpectedProductCount, products.TotalCount);
        var technologyProducts = AssertSuccess(await productService.GetListAsync(
            new ProductListQueryModel { SearchTerm = "DEMO-TEC" }));
        Assert.Equal(5, technologyProducts.TotalCount);
        var lowStockProducts = AssertSuccess(await productService.GetListAsync(
            new ProductListQueryModel { LowStockOnly = true }));
        Assert.Equal(DemoDataCatalog.ExpectedLowStockProductCount, lowStockProducts.TotalCount);

        var orderService = new OrderQueryService(dbContext);
        var orders = AssertSuccess(await orderService.GetListAsync());
        Assert.Equal(2, orders.TotalPages);
        Assert.Equal(DemoDataCatalog.ExpectedOrderCount, orders.TotalCount);
        var draftPurchases = AssertSuccess(await orderService.GetListAsync(
            new OrderListQueryModel
            {
                Type = OrderType.Purchase,
                Status = OrderStatus.Draft
            }));
        Assert.Equal(3, draftPurchases.TotalCount);

        var movementService = new StockMovementQueryService(dbContext);
        var stockMovements = AssertSuccess(await movementService.GetListAsync());
        Assert.Equal(3, stockMovements.TotalPages);
        Assert.Equal(DemoDataCatalog.ExpectedStockMovementCount, stockMovements.TotalCount);
        var purchaseInMovements = AssertSuccess(await movementService.GetListAsync(
            new StockMovementListQueryModel { Type = StockMovementType.PurchaseIn }));
        Assert.Equal(13, purchaseInMovements.TotalCount);
        var saleOutMovements = AssertSuccess(await movementService.GetListAsync(
            new StockMovementListQueryModel { Type = StockMovementType.SaleOut }));
        Assert.Equal(17, saleOutMovements.TotalCount);
        var openingMovements = AssertSuccess(await movementService.GetListAsync(
            new StockMovementListQueryModel { Type = StockMovementType.OpeningBalance, PageSize = 50 }));
        Assert.Equal(DemoDataCatalog.ExpectedOpeningBalanceMovementCount, openingMovements.TotalCount);
        Assert.All(openingMovements.Items, movement =>
        {
            Assert.Null(movement.OrderId);
            Assert.Null(movement.OrderNumber);
        });
    }

    private async Task<IReadOnlyCollection<string>> SeedIdentityUsersAsync()
    {
        await using var dbContext = CreateDbContext();
        var adminRole = new IdentityRole
        {
            Id = "demo-admin-role",
            Name = AppRoles.Admin,
            NormalizedName = AppRoles.Admin.ToUpperInvariant()
        };
        var employeeRole = new IdentityRole
        {
            Id = "demo-employee-role",
            Name = AppRoles.Employee,
            NormalizedName = AppRoles.Employee.ToUpperInvariant()
        };
        var adminUser = CreateUser("demo-admin-user", "admin@stockflow.test");
        var employeeUser = CreateUser("demo-employee-user", "employee@stockflow.test");

        dbContext.Roles.AddRange(adminRole, employeeRole);
        dbContext.Users.AddRange(adminUser, employeeUser);
        dbContext.UserRoles.AddRange(
            new IdentityUserRole<string>
            {
                RoleId = adminRole.Id,
                UserId = adminUser.Id
            },
            new IdentityUserRole<string>
            {
                RoleId = employeeRole.Id,
                UserId = employeeUser.Id
            });
        await dbContext.SaveChangesAsync();

        return [adminUser.Id, employeeUser.Id];
    }

    private async Task<DemoDataSeedOutcome> RunSeederAsync(
        bool enabled,
        string environmentName,
        ILogger<DemoDataSeeder>? logger = null)
    {
        await using var dbContext = CreateDbContext();
        var seeder = new DemoDataSeeder(
            dbContext,
            new TestHostEnvironment(environmentName),
            Microsoft.Extensions.Options.Options.Create(
                new DemoDataOptions { Enabled = enabled }),
            Microsoft.Extensions.Options.Options.Create(new IdentitySeedOptions
            {
                Admin = new IdentitySeedUserOptions { Email = "admin@stockflow.test" },
                Employee = new IdentitySeedUserOptions { Email = "employee@stockflow.test" }
            }),
            logger ?? NullLogger<DemoDataSeeder>.Instance);
        return await seeder.SeedAsync();
    }

    private static ApplicationUser CreateUser(string id, string email)
    {
        return new ApplicationUser
        {
            Id = id,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = $"security-{id}",
            ConcurrencyStamp = $"concurrency-{id}"
        };
    }

    private static async Task<DemoCounts> ReadCountsAsync(ApplicationDbContext dbContext)
    {
        return new DemoCounts(
            await dbContext.Categories.CountAsync(),
            await dbContext.Products.CountAsync(),
            await dbContext.Customers.CountAsync(),
            await dbContext.Suppliers.CountAsync(),
            await dbContext.Orders.CountAsync(),
            await dbContext.OrderItems.CountAsync(),
            await dbContext.StockMovements.CountAsync(),
            await dbContext.OrderNumberCounters.CountAsync());
    }

    private static T AssertSuccess<T>(ServiceResult<T> result)
    {
        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        return Assert.IsType<T>(result.Value);
    }

    private sealed record DemoCounts(
        int Categories,
        int Products,
        int Customers,
        int Suppliers,
        int Orders,
        int OrderItems,
        int StockMovements,
        int OrderNumberCounters)
    {
        public static DemoCounts Empty { get; } = new(0, 0, 0, 0, 0, 0, 0, 0);
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "StockFlow.Tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public IList<string> Messages { get; } = new List<string>();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}
