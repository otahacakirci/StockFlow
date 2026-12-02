using StockFlow.Data;

namespace StockFlow.Services.Common;

/// <summary>
/// Service kayıtlarında tracker temizliği, eşzamanlılık çakışması tanıma ve exception yayılımını tutarlı uygular.
/// </summary>
internal static class TrackedPersistence
{
    internal static async Task SaveChangesAsync(
        ApplicationDbContext dbContext,
        Action<Exception> logUnexpectedFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(logUnexpectedFailure);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
        catch (Exception exception)
        {
            logUnexpectedFailure(exception);
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>
    /// Değişiklikleri kaydeder ve <c>true</c> döner. Satır sürümü uyuşmazlığı veya deadlock kurbanı hatasında çakışmayı
    /// loglar, tracker'ı temizler ve <c>false</c> döner; çağıran tipli <c>Conflict</c> sonucu üretir. İptal ve diğer
    /// hatalarda tracker temizlenir ve exception yeniden fırlatılır.
    /// </summary>
    internal static async Task<bool> TrySaveChangesAsync(
        ApplicationDbContext dbContext,
        Action<Exception> logConflict,
        Action<Exception> logUnexpectedFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(logConflict);
        ArgumentNullException.ThrowIfNull(logUnexpectedFailure);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
        catch (Exception exception) when (SqlServerConcurrency.IsConcurrencyConflict(exception))
        {
            logConflict(exception);
            dbContext.ChangeTracker.Clear();
            return false;
        }
        catch (Exception exception)
        {
            logUnexpectedFailure(exception);
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }
}
