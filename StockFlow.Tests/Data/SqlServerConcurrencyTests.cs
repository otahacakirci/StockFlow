using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Data;
using StockFlow.Entities;
using StockFlow.Tests.Infrastructure;

namespace StockFlow.Tests.Data;

public sealed class SqlServerConcurrencyTests : SqlServerDatabaseTestBase
{
    private const int LockRequestTimeoutErrorNumber = 1222;
    private const int InvalidObjectNameErrorNumber = 208;

    [Fact]
    public async Task LockQueries_OutsideTransaction_ThrowInvalidOperation()
    {
        await using var dbContext = CreateDbContext();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dbContext.LockOrderForUpdateAsync(1, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dbContext.LockProductsForUpdateAsync([1], CancellationToken.None));
    }

    [Fact]
    public async Task LockProductsForUpdateAsync_HoldsUpdateLockUntilTransactionEndsWithoutBlockingPlainReads()
    {
        var productIds = await SeedProductsAsync(2);

        await using var lockingContext = CreateDbContext();
        await using var lockingTransaction = await lockingContext.Database.BeginTransactionAsync();
        var locked = await lockingContext.LockProductsForUpdateAsync(
            [productIds[1], productIds[0], productIds[1]],
            CancellationToken.None);
        Assert.Equal(productIds, locked.Select(product => product.Id).ToList());

        await using var competingContext = CreateDbContext();
        await competingContext.Database.OpenConnectionAsync();
        await competingContext.Database.ExecuteSqlRawAsync("SET LOCK_TIMEOUT 500");

        // Güncelleme kilidi paylaşımlı okumayla uyumludur: listeler ve dashboard bloklanmaz.
        Assert.Equal(
            10,
            await competingContext.Products
                .AsNoTracking()
                .Where(product => product.Id == productIds[0])
                .Select(product => product.StockQuantity)
                .SingleAsync());

        await using (var competingTransaction = await competingContext.Database.BeginTransactionAsync())
        {
            var exception = await Assert.ThrowsAnyAsync<Exception>(
                () => competingContext.LockProductsForUpdateAsync([productIds[0]], CancellationToken.None));
            Assert.Contains(LockRequestTimeoutErrorNumber, SqlErrorNumbers(exception));
            Assert.False(SqlServerConcurrency.IsConcurrencyConflict(exception));
            await competingTransaction.RollbackAsync();
        }

        await lockingTransaction.RollbackAsync();
        competingContext.ChangeTracker.Clear();

        await using var retryTransaction = await competingContext.Database.BeginTransactionAsync();
        var relocked = await competingContext.LockProductsForUpdateAsync(
            [productIds[0]],
            CancellationToken.None);
        Assert.Equal(productIds[0], Assert.Single(relocked).Id);
        await retryTransaction.RollbackAsync();
    }

    [Fact]
    public async Task LockOrderForUpdateAsync_RefreshesAlreadyTrackedOrderWithCurrentValues()
    {
        var orderId = await SeedDraftOrderAsync();

        await using var dbContext = CreateDbContext();
        var staleOrder = await dbContext.Orders.SingleAsync(order => order.Id == orderId);

        await using (var writerContext = CreateDbContext())
        {
            await writerContext.Orders
                .Where(order => order.Id == orderId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    order => order.Status,
                    OrderStatus.Cancelled));
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var lockedOrder = await dbContext.LockOrderForUpdateAsync(orderId, CancellationToken.None);

        Assert.Same(staleOrder, lockedOrder);
        Assert.Equal(OrderStatus.Cancelled, lockedOrder!.Status);
        Assert.Null(await dbContext.LockOrderForUpdateAsync(int.MaxValue, CancellationToken.None));
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task IsConcurrencyConflict_RecognizesRowVersionMismatchAndRealDeadlockVictim()
    {
        Assert.True(SqlServerConcurrency.IsConcurrencyConflict(
            new DbUpdateConcurrencyException("Test satır sürümü çakışması.")));

        var deadlockVictim = await ProvokeDeadlockAsync();

        Assert.Contains(SqlServerConcurrency.DeadlockVictimErrorNumber, SqlErrorNumbers(deadlockVictim));
        Assert.True(SqlServerConcurrency.IsConcurrencyConflict(deadlockVictim));
        Assert.True(SqlServerConcurrency.IsConcurrencyConflict(
            new DbUpdateException("Kayıt sırasında deadlock.", deadlockVictim)));
    }

    [Fact]
    public async Task IsConcurrencyConflict_IgnoresOtherFailures()
    {
        await using var dbContext = CreateDbContext();
        var otherSqlFailure = await Assert.ThrowsAnyAsync<Exception>(
            () => dbContext.Database.ExecuteSqlRawAsync("SELECT 1 FROM [MissingConcurrencyTable]"));

        Assert.Contains(InvalidObjectNameErrorNumber, SqlErrorNumbers(otherSqlFailure));
        Assert.False(SqlServerConcurrency.IsConcurrencyConflict(otherSqlFailure));
        Assert.False(SqlServerConcurrency.IsConcurrencyConflict(
            new DbUpdateException("Başka bir kayıt hatası.", otherSqlFailure)));
        Assert.False(SqlServerConcurrency.IsConcurrencyConflict(new InvalidOperationException()));
    }

    // İki transaction aynı iki satırı ters sırayla günceller; SQL Server biri için 1205 üretir.
    private async Task<Exception> ProvokeDeadlockAsync()
    {
        var productIds = await SeedProductsAsync(2);

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();
        await using var firstTransaction = await firstContext.Database.BeginTransactionAsync();
        await using var secondTransaction = await secondContext.Database.BeginTransactionAsync();

        await TouchProductAsync(firstContext, productIds[0]);
        await TouchProductAsync(secondContext, productIds[1]);

        var firstCrossUpdate = Task.Run(() => TouchProductAsync(firstContext, productIds[1]));
        var secondCrossUpdate = Task.Run(() => TouchProductAsync(secondContext, productIds[0]));
        var outcomes = await Task.WhenAll(
            CaptureFailureAsync(firstCrossUpdate),
            CaptureFailureAsync(secondCrossUpdate));

        return Assert.Single(outcomes.OfType<Exception>());
    }

    private static Task TouchProductAsync(ApplicationDbContext dbContext, int productId)
    {
        return dbContext.Database.ExecuteSqlAsync(
            $"UPDATE [Products] SET [MinimumStockQuantity] = [MinimumStockQuantity] + 1 WHERE [Id] = {productId}");
    }

    private static async Task<Exception?> CaptureFailureAsync(Task operation)
    {
        try
        {
            await operation;
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static List<int> SqlErrorNumbers(Exception exception)
    {
        var numbers = new List<int>();
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
            {
                numbers.AddRange(sqlException.Errors.Cast<SqlError>().Select(error => error.Number));
            }
        }

        return numbers;
    }

    private async Task<List<int>> SeedProductsAsync(int count)
    {
        await using var dbContext = CreateDbContext();
        var category = new Category { Name = "Concurrency Test Category" };
        var products = Enumerable.Range(1, count)
            .Select(index => new Product
            {
                Name = $"Concurrency Product {index}",
                Sku = $"CONC-{index}-{Guid.NewGuid():N}",
                Price = 5.00m,
                StockQuantity = 10,
                MinimumStockQuantity = 0,
                Category = category
            })
            .ToList();
        dbContext.Products.AddRange(products);
        await dbContext.SaveChangesAsync();
        return products.Select(product => product.Id).Order().ToList();
    }

    private async Task<int> SeedDraftOrderAsync()
    {
        var productId = (await SeedProductsAsync(1))[0];
        await using var dbContext = CreateDbContext();
        var order = new Order
        {
            OrderNumber = Guid.NewGuid().ToString("N"),
            Type = OrderType.Sale,
            Status = OrderStatus.Draft,
            OrderDate = DateTime.UtcNow,
            TotalAmount = 5.00m,
            Customer = new Customer { Name = "Concurrency Test Customer" },
            Items = [new OrderItem { ProductId = productId, Quantity = 1, UnitPrice = 5.00m }]
        };
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();
        return order.Id;
    }
}
