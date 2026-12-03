using StockFlow.Application.Common;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Web.Services.Common;

/// <summary>
/// Bir kayıt işleminde beklenen kalıcılaştırma hatalarını tipli <see cref="ServiceError"/> karşılıklarıyla tanımlar:
/// kısıt adına göre benzersizlik/FK ihlalleri ve isteğe bağlı eşzamanlılık çakışması.
/// </summary>
internal sealed record ExpectedSaveFailures(
    IReadOnlyDictionary<string, ServiceError> ConstraintViolations,
    ServiceError? ConcurrencyConflict = null)
{
    /// <summary>
    /// Exception beklenen bir hataya karşılık geliyorsa onu döner; aksi hâlde <c>null</c> döner.
    /// </summary>
    internal ServiceError? Resolve(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (ConcurrencyConflict is not null && SqlServerConcurrency.IsConcurrencyConflict(exception))
        {
            return ConcurrencyConflict;
        }

        var constraintName = SqlServerConstraintViolation.FindConstraintName(exception);
        return constraintName is null
            ? null
            : ConstraintViolations.GetValueOrDefault(constraintName);
    }
}
