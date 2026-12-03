using StockFlow.Application.Ports;

namespace StockFlow.Application.Common;

/// <summary>
/// Bir kayıt işleminde beklenen kalıcılaştırma hatalarını tipli <see cref="ServiceError"/> karşılıklarıyla tanımlar:
/// <see cref="PersistenceConstraint"/> ihlalleri ve isteğe bağlı eşzamanlılık çakışması.
/// </summary>
internal sealed record ExpectedSaveFailures(
    IReadOnlyDictionary<PersistenceConstraint, ServiceError> ConstraintViolations,
    ServiceError? ConcurrencyConflict = null)
{
    /// <summary>
    /// Exception beklenen bir hataya karşılık geliyorsa onu döner; aksi hâlde <c>null</c> döner.
    /// Sınıflandırmayı kaydı yapan port sağlar.
    /// </summary>
    internal ServiceError? Resolve(Exception exception, ITrackedChanges changes)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(changes);

        if (ConcurrencyConflict is not null && changes.IsConcurrencyConflict(exception))
        {
            return ConcurrencyConflict;
        }

        return changes.FindViolatedConstraint(exception) is { } constraint
            ? ConstraintViolations.GetValueOrDefault(constraint)
            : null;
    }
}
