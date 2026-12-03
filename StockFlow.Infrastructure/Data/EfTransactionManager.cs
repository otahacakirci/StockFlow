using Microsoft.EntityFrameworkCore.Storage;
using StockFlow.Application.Ports;

namespace StockFlow.Infrastructure.Data;

/// <summary>
/// Use-case transaction port'unun EF Core implementasyonu. Transaction aynı kapsamdaki
/// <see cref="ApplicationDbContext"/> üzerinde açılır; repository'ler ve kilit sorguları ona katılır.
/// </summary>
internal sealed class EfTransactionManager(ApplicationDbContext dbContext) : ITransactionManager
{
    public async Task<IApplicationTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        return new EfTransaction(await dbContext.Database.BeginTransactionAsync(cancellationToken));
    }

    private sealed class EfTransaction(IDbContextTransaction transaction) : IApplicationTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken)
        {
            return transaction.CommitAsync(cancellationToken);
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            return transaction.RollbackAsync(cancellationToken);
        }

        public ValueTask DisposeAsync()
        {
            return transaction.DisposeAsync();
        }
    }
}
