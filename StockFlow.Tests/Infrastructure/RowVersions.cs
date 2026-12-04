using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Tests.Infrastructure;

/// <summary>
/// Kaydın kalıcı satır sürümünü, formun veya eylem sayfasının gönderdiği token biçiminde okur (DEC-019). Okuma izlemesizdir;
/// aynı bağlamı kullanan Service'in değişiklik izleyicisini etkilemez.
/// </summary>
internal static class RowVersions
{
    public static async Task<string> OfOrderAsync(ApplicationDbContext dbContext, int orderId)
    {
        return RowVersionToken.Format(await dbContext.Orders
            .AsNoTracking()
            .Where(order => order.Id == orderId)
            .Select(order => order.RowVersion)
            .SingleAsync());
    }

    public static async Task<string> OfProductAsync(ApplicationDbContext dbContext, int productId)
    {
        return RowVersionToken.Format(await dbContext.Products
            .AsNoTracking()
            .Where(product => product.Id == productId)
            .Select(product => product.RowVersion)
            .SingleAsync());
    }
}
