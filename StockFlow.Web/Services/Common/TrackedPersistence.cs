using StockFlow.Application.Common;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Web.Services.Common;

/// <summary>
/// Service kayıtlarında tracker temizliği, beklenen hata eşlemesi ve exception yayılımını tutarlı uygular.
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
    /// Değişiklikleri kaydeder ve <c>null</c> döner. Hata <paramref name="expectedFailures"/> içinde tanımlıysa onu
    /// loglar, tracker'ı temizler ve karşılık gelen tipli hatayı döner. İptal ve diğer hatalarda tracker temizlenir ve
    /// exception yeniden fırlatılır.
    /// </summary>
    internal static async Task<ServiceError?> TrySaveChangesAsync(
        ApplicationDbContext dbContext,
        ExpectedSaveFailures expectedFailures,
        Action<Exception, ServiceError> logExpectedFailure,
        Action<Exception> logUnexpectedFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(expectedFailures);
        ArgumentNullException.ThrowIfNull(logExpectedFailure);
        ArgumentNullException.ThrowIfNull(logUnexpectedFailure);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (OperationCanceledException)
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
        catch (Exception exception)
        {
            var expectedError = expectedFailures.Resolve(exception);
            if (expectedError is null)
            {
                logUnexpectedFailure(exception);
                dbContext.ChangeTracker.Clear();
                throw;
            }

            logExpectedFailure(exception, expectedError);
            dbContext.ChangeTracker.Clear();
            return expectedError;
        }
    }
}
