using StockFlow.Application.Ports;

namespace StockFlow.Infrastructure.Data.Repositories;

/// <summary>
/// Repository'lerin ortak kayıt davranışı: aynı kapsamdaki <see cref="ApplicationDbContext"/> değişiklik izleyicisini
/// yazar, boşaltır ve SQL Server kayıt hatalarını port diline çevirir. CRUD işlemi sunmaz.
/// </summary>
internal abstract class TrackedRepository(ApplicationDbContext dbContext) : ITrackedChanges
{
    protected ApplicationDbContext DbContext { get; } = dbContext;

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return DbContext.SaveChangesAsync(cancellationToken);
    }

    public void DiscardChanges()
    {
        DbContext.ChangeTracker.Clear();
    }

    public bool IsConcurrencyConflict(Exception exception)
    {
        return SqlServerConcurrency.IsConcurrencyConflict(exception);
    }

    public PersistenceConstraint? FindViolatedConstraint(Exception exception)
    {
        var constraintName = SqlServerConstraintViolation.FindConstraintName(exception);
        return constraintName is null ? null : DatabaseConstraintNames.ToPersistenceConstraint(constraintName);
    }
}
