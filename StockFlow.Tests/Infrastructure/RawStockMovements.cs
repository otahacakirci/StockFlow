using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Tests.Infrastructure;

/// <summary>
/// <c>StockMovements</c> tablosuna Domain'i atlayarak tek satır yazar (DEC-018). Yalnız Domain'in bilinçli olarak
/// üretmediği satırlara ihtiyaç duyan testler içindir: CHECK kısıtını deneyen şema testleri ve keyfi tarih/sayıda
/// hareket üzerinde filtre ile sıralamayı doğrulayan sorgu testleri. Ürün stoğu güncellenmez; bu satırlar defter
/// değişmezini kanıtlamak için kullanılmaz.
/// </summary>
internal static class RawStockMovements
{
    public static async Task<int> InsertAsync(
        ApplicationDbContext dbContext,
        int productId,
        int? orderId,
        StockMovementType type,
        int quantity,
        string description,
        DateTime movementDateUtc)
    {
        var movementDate = new SqlParameter("@movementDate", SqlDbType.DateTime2) { Value = movementDateUtc };
        var ids = await dbContext.Database
            .SqlQuery<int>(
                $"""
                INSERT INTO [StockMovements] ([ProductId], [OrderId], [Type], [Quantity], [Description], [MovementDate])
                OUTPUT INSERTED.[Id] AS [Value]
                VALUES ({productId}, {orderId}, {(int)type}, {quantity}, {description}, {movementDate})
                """)
            .ToListAsync();
        return Assert.Single(ids);
    }
}
