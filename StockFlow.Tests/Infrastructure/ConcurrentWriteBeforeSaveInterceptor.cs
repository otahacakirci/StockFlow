using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace StockFlow.Tests.Infrastructure;

/// <summary>
/// Service ön kontrolü ile kaydı arasına bir kez başka bir yazım sokarak yarışı deterministik biçimde üretir.
/// <paramref name="appliesTo"/> yalnız hedeflenen kaydı seçer; diğer kayıtlar (ör. Identity) etkilenmez.
/// </summary>
internal sealed class ConcurrentWriteBeforeSaveInterceptor(
    Func<DbContext, bool> appliesTo,
    Func<DbContext, Task> concurrentWrite) : SaveChangesInterceptor
{
    private int _fired;

    internal bool HasFired => _fired == 1;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var dbContext = eventData.Context!;
        if (appliesTo(dbContext) && Interlocked.Exchange(ref _fired, 1) == 0)
        {
            await concurrentWrite(dbContext);
        }

        return result;
    }
}
