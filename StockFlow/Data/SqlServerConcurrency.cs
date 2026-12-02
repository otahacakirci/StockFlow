using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Entities;

namespace StockFlow.Data;

/// <summary>
/// DEC-008 eşzamanlılık sözleşmesinin SQL Server'a özgü parçalarını tek yerde toplar: açık transaction içinde
/// sipariş ve ürün satırlarına güncelleme kilidi (<c>UPDLOCK, ROWLOCK</c>) alan sorgular ve satır sürümü
/// uyuşmazlığı ile deadlock kurbanı hatalarını çakışma olarak tanıyan sınıflandırıcı.
/// </summary>
/// <remarks>
/// Kilit sırası her akışta aynıdır: önce sipariş, sonra ürünler artan <c>Id</c> sırasıyla. Kilitler transaction
/// sonuna kadar tutulur; ikinci istek kilidi bekler ve kilit alındığında güncel veriyi görür.
/// </remarks>
internal static class SqlServerConcurrency
{
    internal const int DeadlockVictimErrorNumber = 1205;

    /// <summary>
    /// Siparişi açık transaction içinde güncelleme kilidiyle okur ve izlemeye alır. Sipariş yoksa <c>null</c> döner.
    /// </summary>
    internal static async Task<Order?> LockOrderForUpdateAsync(
        this ApplicationDbContext dbContext,
        int orderId,
        CancellationToken cancellationToken)
    {
        EnsureTransaction(dbContext);
        var wasTracked = dbContext.ChangeTracker
            .Entries<Order>()
            .Any(entry => entry.Entity.Id == orderId);

        var order = await dbContext.Orders
            .FromSql($"SELECT * FROM [Orders] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {orderId}")
            .SingleOrDefaultAsync(cancellationToken);

        if (order is not null && wasTracked)
        {
            await dbContext.Entry(order).ReloadAsync(cancellationToken);
        }

        return order;
    }

    /// <summary>
    /// Ürünleri açık transaction içinde artan <c>Id</c> sırasıyla tek tek güncelleme kilidiyle okur ve izlemeye alır.
    /// Bulunamayan ürünler sonuçta yer almaz.
    /// </summary>
    internal static async Task<IReadOnlyList<Product>> LockProductsForUpdateAsync(
        this ApplicationDbContext dbContext,
        IEnumerable<int> productIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(productIds);
        EnsureTransaction(dbContext);

        var orderedProductIds = productIds
            .Distinct()
            .Order()
            .ToList();
        var trackedProductIds = dbContext.ChangeTracker
            .Entries<Product>()
            .Select(entry => entry.Entity.Id)
            .ToHashSet();
        var products = new List<Product>(orderedProductIds.Count);

        // Tek sorgu yerine sıralı tekil kilit: kilit edinme sırası plana bırakılmaz, deadlock önlenir.
        foreach (var productId in orderedProductIds)
        {
            var product = await dbContext.Products
                .FromSql($"SELECT * FROM [Products] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {productId}")
                .SingleOrDefaultAsync(cancellationToken);

            if (product is null)
            {
                continue;
            }

            if (trackedProductIds.Contains(productId))
            {
                await dbContext.Entry(product).ReloadAsync(cancellationToken);
            }

            products.Add(product);
        }

        return products;
    }

    /// <summary>
    /// Exception zincirinde satır sürümü uyuşmazlığı (<see cref="DbUpdateConcurrencyException"/>) veya SQL Server
    /// deadlock kurbanı hatası (1205) varsa <c>true</c> döner.
    /// </summary>
    internal static bool IsConcurrencyConflict(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException)
            {
                return true;
            }

            if (current is SqlException sqlException
                && sqlException.Errors.Cast<SqlError>().Any(error => error.Number == DeadlockVictimErrorNumber))
            {
                return true;
            }
        }

        return false;
    }

    private static void EnsureTransaction(ApplicationDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Güncelleme kilidi yalnızca açık bir veritabanı transaction'ı içinde alınabilir.");
        }
    }
}
