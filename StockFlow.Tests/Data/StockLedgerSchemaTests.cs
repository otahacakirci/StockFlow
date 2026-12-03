using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;

namespace StockFlow.Tests.Data;

/// <summary>
/// Stok defteri şemasını (DEC-014) gerçek SQL Server'da kanıtlar: türe göre sipariş bağı kısıtı ve
/// eski veriyi deftere taşıyan backfill migration'ı.
/// </summary>
public sealed class StockLedgerSchemaTests : SqlServerDatabaseTestBase
{
    private const string OrderReferenceConstraint = "CK_StockMovements_OrderReference_MatchesType";
    private const string PreviousMigration = "20261202144139_AddRowVersionToProductsAndOrders";
    private const string LedgerMigration = "20261202183125_ExpandStockMovementLedger";

    [Theory]
    [InlineData(StockMovementType.PurchaseIn, true)]
    [InlineData(StockMovementType.SaleOut, true)]
    [InlineData(StockMovementType.ReturnIn, true)]
    [InlineData(StockMovementType.ReturnOut, true)]
    [InlineData(StockMovementType.OpeningBalance, false)]
    [InlineData(StockMovementType.AdjustmentIn, false)]
    [InlineData(StockMovementType.AdjustmentOut, false)]
    [InlineData(StockMovementType.TransferIn, false)]
    [InlineData(StockMovementType.TransferOut, false)]
    public async Task OrderReferenceConstraint_AcceptsOnlyTheReferenceShapeOfEachType(
        StockMovementType type,
        bool requiresOrder)
    {
        var (productId, orderId) = await SeedProductAndOrderAsync();

        // Doğru biçim kabul edilir.
        await InsertMovementAsync(productId, requiresOrder ? orderId : null, type);

        // Ters biçim CHECK ile reddedilir.
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            InsertMovementAsync(productId, requiresOrder ? null : orderId, type));
        Assert.Equal(OrderReferenceConstraint, SqlServerConstraintViolation.FindConstraintName(exception));

        await using var verification = CreateDbContext();
        Assert.Equal(1, await verification.StockMovements.CountAsync());
    }

    [Fact]
    public async Task TypeConstraints_RejectUndefinedValueWithOrWithoutOrder()
    {
        var (productId, orderId) = await SeedProductAndOrderAsync();

        // Tanımsız tür iki CHECK'i birden ihlal eder; SQL Server hangisini raporlarsa raporlasın kayıt reddedilir.
        foreach (var candidateOrderId in new int?[] { null, orderId })
        {
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
                InsertMovementAsync(productId, candidateOrderId, (StockMovementType)10));
            Assert.Contains(
                SqlServerConstraintViolation.FindConstraintName(exception),
                new[] { "CK_StockMovements_Type_Valid", OrderReferenceConstraint });
        }

        await using var verification = CreateDbContext();
        Assert.False(await verification.StockMovements.AnyAsync());
    }

    [Fact]
    public async Task LedgerMigration_BackfillsOpeningBalanceForStockNotExplainedByLegacyMovements()
    {
        await MigrateToAsync(PreviousMigration);
        await ExecuteLegacySqlAsync(
            """
            DECLARE @categoryId int, @supplierId int, @customerId int;
            DECLARE @purchaseId int, @saleId int, @productA int, @productD int;

            INSERT INTO [Categories] ([Name]) VALUES (N'Legacy');
            SET @categoryId = SCOPE_IDENTITY();
            INSERT INTO [Suppliers] ([CompanyName]) VALUES (N'Legacy Supplier');
            SET @supplierId = SCOPE_IDENTITY();
            INSERT INTO [Customers] ([Name]) VALUES (N'Legacy Customer');
            SET @customerId = SCOPE_IDENTITY();

            INSERT INTO [Products] ([Name], [Sku], [Price], [StockQuantity], [MinimumStockQuantity], [CategoryId])
            VALUES (N'A', N'LEGACY-A', 1.00, 10, 0, @categoryId);
            SET @productA = SCOPE_IDENTITY();
            INSERT INTO [Products] ([Name], [Sku], [Price], [StockQuantity], [MinimumStockQuantity], [CategoryId])
            VALUES (N'B', N'LEGACY-B', 1.00, 5, 0, @categoryId),
                   (N'C', N'LEGACY-C', 1.00, 0, 0, @categoryId);
            INSERT INTO [Products] ([Name], [Sku], [Price], [StockQuantity], [MinimumStockQuantity], [CategoryId])
            VALUES (N'D', N'LEGACY-D', 1.00, 2, 0, @categoryId);
            SET @productD = SCOPE_IDENTITY();

            INSERT INTO [Orders] ([OrderNumber], [Type], [Status], [OrderDate], [TotalAmount], [SupplierId])
            VALUES (N'LEGACY-PO', 2, 2, '2026-07-01T09:00:00', 6.00, @supplierId);
            SET @purchaseId = SCOPE_IDENTITY();
            INSERT INTO [Orders] ([OrderNumber], [Type], [Status], [OrderDate], [TotalAmount], [CustomerId])
            VALUES (N'LEGACY-SO', 1, 2, '2026-07-05T09:00:00', 1.00, @customerId);
            SET @saleId = SCOPE_IDENTITY();

            INSERT INTO [StockMovements] ([OrderId], [ProductId], [Type], [Quantity], [Description], [MovementDate])
            VALUES (@purchaseId, @productA, 1, 4, N'Legacy in', '2026-07-01T11:00:00'),
                   (@saleId, @productA, 2, 1, N'Legacy out', '2026-07-05T11:00:00'),
                   (@purchaseId, @productD, 1, 2, N'Legacy in', '2026-07-01T11:00:00');
            """);

        await MigrateToAsync(LedgerMigration);

        await using var verification = CreateDbContext();
        Assert.Equal(LedgerMigration, (await verification.Database.GetAppliedMigrationsAsync()).Last());

        var movements = await verification.StockMovements
            .AsNoTracking()
            .Select(movement => new
            {
                movement.Product.Sku,
                movement.OrderId,
                movement.Type,
                movement.Quantity,
                movement.MovementDate
            })
            .ToListAsync();

        // Eski satırlar aynı int değeriyle PurchaseIn / SaleOut olarak okunur ve siparişe bağlı kalır.
        Assert.Equal(2, movements.Count(movement => movement.Type == StockMovementType.PurchaseIn && movement.OrderId != null));
        Assert.Equal(1, movements.Count(movement => movement.Type == StockMovementType.SaleOut && movement.OrderId != null));

        var openings = movements.Where(movement => movement.Type == StockMovementType.OpeningBalance).ToList();
        Assert.Equal(2, openings.Count);
        Assert.All(openings, opening => Assert.Null(opening.OrderId));

        var openingA = Assert.Single(openings, opening => opening.Sku == "LEGACY-A");
        Assert.Equal(7, openingA.Quantity);
        Assert.Equal(new DateTime(2026, 7, 1, 11, 0, 0), openingA.MovementDate);

        var openingB = Assert.Single(openings, opening => opening.Sku == "LEGACY-B");
        Assert.Equal(5, openingB.Quantity);

        Assert.DoesNotContain(openings, opening => opening.Sku is "LEGACY-C" or "LEGACY-D");
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verification);
    }

    [Fact]
    public async Task LedgerMigration_WhenLegacyMovementsExceedStock_StopsWithoutPartialChanges()
    {
        await MigrateToAsync(PreviousMigration);
        await ExecuteLegacySqlAsync(
            """
            DECLARE @categoryId int, @supplierId int, @purchaseId int, @productId int;

            INSERT INTO [Categories] ([Name]) VALUES (N'Legacy');
            SET @categoryId = SCOPE_IDENTITY();
            INSERT INTO [Suppliers] ([CompanyName]) VALUES (N'Legacy Supplier');
            SET @supplierId = SCOPE_IDENTITY();
            INSERT INTO [Products] ([Name], [Sku], [Price], [StockQuantity], [MinimumStockQuantity], [CategoryId])
            VALUES (N'Corrupt', N'LEGACY-CORRUPT', 1.00, 1, 0, @categoryId);
            SET @productId = SCOPE_IDENTITY();
            INSERT INTO [Products] ([Name], [Sku], [Price], [StockQuantity], [MinimumStockQuantity], [CategoryId])
            VALUES (N'Healthy', N'LEGACY-HEALTHY', 1.00, 8, 0, @categoryId);
            INSERT INTO [Orders] ([OrderNumber], [Type], [Status], [OrderDate], [TotalAmount], [SupplierId])
            VALUES (N'LEGACY-PO', 2, 2, '2026-07-01T09:00:00', 3.00, @supplierId);
            SET @purchaseId = SCOPE_IDENTITY();
            INSERT INTO [StockMovements] ([OrderId], [ProductId], [Type], [Quantity], [Description], [MovementDate])
            VALUES (@purchaseId, @productId, 1, 3, N'Legacy in', '2026-07-01T11:00:00');
            """);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => MigrateToAsync(null));

        var sqlException = FindSqlException(exception);
        Assert.NotNull(sqlException);
        Assert.Equal(50001, sqlException.Number);

        await using var verification = CreateDbContext();
        Assert.Equal(PreviousMigration, (await verification.Database.GetAppliedMigrationsAsync()).Last());
        var rows = await verification.Database
            .SqlQueryRaw<int>("SELECT [Type] AS [Value] FROM [StockMovements]")
            .ToListAsync();
        Assert.Equal(new[] { 1 }, rows);
        var orderIdNullable = await verification.Database
            .SqlQueryRaw<bool>(
                "SELECT CAST(COLUMNPROPERTY(OBJECT_ID(N'[StockMovements]'), N'OrderId', 'AllowsNull') AS bit) AS [Value]")
            .SingleAsync();
        Assert.False(orderIdNullable);
    }

    private async Task MigrateToAsync(string? targetMigration)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.GetService<IMigrator>().MigrateAsync(targetMigration);
    }

    private async Task ExecuteLegacySqlAsync(string sql)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlRawAsync(sql);
    }

    private async Task<(int ProductId, int OrderId)> SeedProductAndOrderAsync()
    {
        await using var dbContext = CreateDbContext();
        var product = new Product
        {
            Name = "Ledger Product",
            Sku = "LEDGER-SCHEMA",
            Price = 1.00m,
            StockQuantity = 0,
            MinimumStockQuantity = 0,
            Category = new Category { Name = "Ledger" }
        };
        var order = new Order
        {
            OrderNumber = Guid.NewGuid().ToString("N"),
            Type = OrderType.Purchase,
            Status = OrderStatus.Confirmed,
            OrderDate = DateTime.UtcNow,
            TotalAmount = 1.00m,
            Supplier = new Supplier { CompanyName = "Ledger Supplier" }
        };
        dbContext.AddRange(product, order);
        await dbContext.SaveChangesAsync();
        return (product.Id, order.Id);
    }

    private async Task InsertMovementAsync(int productId, int? orderId, StockMovementType type)
    {
        await using var dbContext = CreateDbContext();
        dbContext.StockMovements.Add(new StockMovement
        {
            ProductId = productId,
            OrderId = orderId,
            Type = type,
            Quantity = 1,
            Description = "Ledger schema test",
            MovementDate = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync();
    }

    private static SqlException? FindSqlException(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
            {
                return sqlException;
            }
        }

        return null;
    }
}
