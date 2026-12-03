namespace StockFlow.Application.Ports;

/// <summary>
/// Transaction sınırını use-case'te tutan dar port (DEC-007). Repository veya genel unit of work değildir.
/// </summary>
public interface ITransactionManager
{
    Task<IApplicationTransaction> BeginAsync(CancellationToken cancellationToken);
}

/// <summary>Açık veritabanı transaction'ı; commit edilmeden bırakılırsa geri alınır.</summary>
public interface IApplicationTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);

    Task RollbackAsync(CancellationToken cancellationToken);
}
