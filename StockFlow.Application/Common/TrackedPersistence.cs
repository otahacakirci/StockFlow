using StockFlow.Application.Ports;

namespace StockFlow.Application.Common;

/// <summary>
/// Service kayıtlarında izlenen değişikliklerin temizliği, beklenen hata eşlemesi ve exception yayılımını tutarlı uygular.
/// </summary>
internal static class TrackedPersistence
{
    internal static async Task SaveChangesAsync(
        ITrackedChanges changes,
        Action<Exception> logUnexpectedFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(logUnexpectedFailure);

        try
        {
            await changes.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            changes.DiscardChanges();
            throw;
        }
        catch (Exception exception)
        {
            logUnexpectedFailure(exception);
            changes.DiscardChanges();
            throw;
        }
    }

    /// <summary>
    /// Değişiklikleri kaydeder ve <c>null</c> döner. Hata <paramref name="expectedFailures"/> içinde tanımlıysa onu
    /// loglar, tracker'ı temizler ve karşılık gelen tipli hatayı döner. İptal ve diğer hatalarda tracker temizlenir ve
    /// exception yeniden fırlatılır.
    /// </summary>
    internal static async Task<ServiceError?> TrySaveChangesAsync(
        ITrackedChanges changes,
        ExpectedSaveFailures expectedFailures,
        Action<Exception, ServiceError> logExpectedFailure,
        Action<Exception> logUnexpectedFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(expectedFailures);
        ArgumentNullException.ThrowIfNull(logExpectedFailure);
        ArgumentNullException.ThrowIfNull(logUnexpectedFailure);

        try
        {
            await changes.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (OperationCanceledException)
        {
            changes.DiscardChanges();
            throw;
        }
        catch (Exception exception)
        {
            var expectedError = expectedFailures.Resolve(exception, changes);
            if (expectedError is null)
            {
                logUnexpectedFailure(exception);
                changes.DiscardChanges();
                throw;
            }

            logExpectedFailure(exception, expectedError);
            changes.DiscardChanges();
            return expectedError;
        }
    }
}
