using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş yazımlarının transaction sınırı. Draft mutasyonlarında siparişi güncelleme kilidiyle okur ve var/Draft
/// olduğunu kilit altında doğrular (BR-CONC-05); beklenen hatada rollback, başarıda tek kayıt + commit yapar. Satır
/// sürümü uyuşmazlığı ve deadlock kurbanı <see cref="ServiceErrorCategory.Conflict"/>'e (BR-CONC-06), diğer hatalar
/// rollback ve tracker temizliğinden sonra yeniden fırlatmaya eşlenir. Generic unit of work değildir (DEC-007).
/// </summary>
internal sealed class OrderTransactionBoundary(
    IOrderRepository orders,
    ITransactionManager transactions,
    ILogger<OrderTransactionBoundary> logger)
{
    /// <summary>
    /// Siparişi kilitleyip Draft ise <paramref name="work"/>'ü çalıştırır. İş hata listesi dönerse rollback edilir;
    /// boş liste dönerse izlenen bütün değişiklikler tek <c>SaveChangesAsync</c> ile yazılıp commit edilir.
    /// </summary>
    public async Task<LockedDraftOutcome> ExecuteOnLockedDraftAsync(
        int orderId,
        string operation,
        Func<Order, Task<IReadOnlyList<ServiceError>>> work,
        CancellationToken cancellationToken)
    {
        await using var transaction = await transactions.BeginAsync(cancellationToken);

        try
        {
            var order = await orders.LockForUpdateAsync(orderId, cancellationToken);
            IReadOnlyList<ServiceError> errors;
            if (order is null)
            {
                errors = [OrderServiceErrors.OrderNotFound()];
            }
            else if (order.Status != OrderStatus.Draft)
            {
                logger.LogWarning(
                    "Order {OrderId} operation {Operation} rejected because status is {OrderStatus}.",
                    order.Id,
                    operation,
                    order.Status);
                errors = [OrderServiceErrors.OrderNotDraft(operation)];
            }
            else
            {
                errors = await work(order);
            }

            if (errors.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                orders.DiscardChanges();
                return new LockedDraftOutcome(order, errors);
            }

            await orders.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new LockedDraftOutcome(order, []);
        }
        catch (OperationCanceledException)
        {
            await RollbackQuietlyAsync(transaction, orderId);
            orders.DiscardChanges();
            throw;
        }
        catch (Exception exception) when (orders.IsConcurrencyConflict(exception))
        {
            await RollbackQuietlyAsync(transaction, orderId);
            orders.DiscardChanges();
            logger.LogWarning(
                exception,
                "Order {OrderId} operation {Operation} rejected because of a concurrency conflict.",
                orderId,
                operation);
            return new LockedDraftOutcome(null, [OrderServiceErrors.ConcurrencyConflict()]);
        }
        catch (Exception exception)
        {
            await RollbackQuietlyAsync(transaction, orderId);
            logger.LogError(exception, "Order {OrderId} operation {Operation} failed.", orderId, operation);
            orders.DiscardChanges();
            throw;
        }
    }

    /// <summary>
    /// <paramref name="work"/>'ü açık transaction içinde çalıştırıp commit eder (ör. DEC-016 sipariş numarası sayacı ve
    /// yeni Draft). Herhangi bir hatada rollback eder, tracker'ı temizler ve hatayı yeniden fırlatır.
    /// </summary>
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
    {
        await using var transaction = await transactions.BeginAsync(cancellationToken);

        try
        {
            var result = await work();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await RollbackQuietlyAsync(transaction, orderId: 0);
            orders.DiscardChanges();
            throw;
        }
    }

    // Rollback hatasını loglar ancak asıl exception'ı maskelemez.
    private async Task RollbackQuietlyAsync(IApplicationTransaction transaction, int orderId)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception rollbackException)
        {
            logger.LogError(rollbackException, "Order {OrderId} transaction rollback failed.", orderId);
        }
    }
}

/// <summary>Kilitli Draft işleminin sonucu: kilitlenen sipariş (bulunamadı veya çakışmada <c>null</c>) ve hatalar.</summary>
internal sealed record LockedDraftOutcome(Order? Order, IReadOnlyList<ServiceError> Errors)
{
    public bool Succeeded => Errors.Count == 0;
}
