using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Tests.Infrastructure;

/// <summary>
/// Stok defteri değişmezini doğrular: her ürün için hareketlerin işaretli net toplamı mevcut stoğa eşittir (FR-STOCK-08).
/// Çağıran, kalıcı durumu görmek için yeni bir <see cref="ApplicationDbContext"/> vermelidir.
/// </summary>
internal static class StockLedgerAssertions
{
    public static async Task AssertLedgerMatchesStockAsync(ApplicationDbContext dbContext)
    {
        var products = await dbContext.Products
            .AsNoTracking()
            .Select(product => new { product.Id, product.Sku, product.StockQuantity })
            .ToListAsync();
        var movements = await dbContext.StockMovements
            .AsNoTracking()
            .Select(movement => new { movement.ProductId, movement.Type, movement.Quantity })
            .ToListAsync();
        var netByProduct = movements
            .GroupBy(movement => movement.ProductId)
            .ToDictionary(
                group => group.Key,
                group => group.Sum(movement => (long)movement.Type.SignedQuantity(movement.Quantity)));

        Assert.NotEmpty(products);
        Assert.All(products, product =>
        {
            var net = netByProduct.GetValueOrDefault(product.Id);
            Assert.True(
                net == product.StockQuantity,
                $"Ürün {product.Id} ({product.Sku}) için hareket net toplamı {net}, mevcut stok {product.StockQuantity}.");
        });
    }
}
