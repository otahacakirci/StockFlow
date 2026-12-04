using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş yazımlarının transaction sınırı. Draft mutasyonlarında siparişi güncelleme kilidiyle okur; var/Draft
/// olduğunu ve formun beklediği satır sürümünü kilit altında doğrular (BR-CONC-05, BR-CONC-07); beklenen hatada
/// rollback, başarıda tek kayıt + commit yapar. Bayat satır sürümü, kayıttaki satır sürümü uyuşmazlığı ve deadlock kurbanı <see cref="ServiceErrorCategory.Conflict"/>'e (BR-CONC-06), çağıranın beklediği
/// kısıt yarışı (<see cref="ExpectedConstraintRace"/>) ön kontrolle aynı tipli hataya (DEC-013), diğer hatalar rollback ve
/// tracker temizliğinden sonra yeniden fırlatmaya eşlenir. Generic unit of work değildir (DEC-007).
/// </summary>
internal sealed class OrderTransactionBoundary(
    IOrderRepository orders,
    ITransactionManager transactions,
    ILogger<OrderTransactionBoundary> logger)
{
    /// <summary>
    /// Siparişi kilitleyip Draft ise ve satır sürümü <paramref name="expectedRowVersion"/> ile eşleşiyorsa
    /// <paramref name="work"/>'ü çalıştırır; eşleşmezse <c>order.concurrency_conflict</c> döner (DEC-019). Terminal
    /// durum sürümden önce denetlenir ve <c>BusinessRule</c> kalır. İş hata listesi dönerse rollback edilir;
    /// boş liste dönerse izlenen bütün değişiklikler tek <c>SaveChangesAsync</c> ile yazılıp commit edilir. Kayıt
    /// <paramref name="expectedRace"/> kısıtlarından birini ihlal ederse rollback edilir ve çözümleyicinin hataları döner.
    /// </summary>
    public async Task<LockedDraftOutcome> ExecuteOnLockedDraftAsync(
        int orderId,
        string? expectedRowVersion,
        string operation,
        Func<Order, Task<IReadOnlyList<ServiceError>>> work,
        CancellationToken cancellationToken,
        ExpectedConstraintRace? expectedRace = null)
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
            else if (!RowVersionToken.Matches(order.RowVersion, expectedRowVersion))
            {
                logger.LogWarning(
                    "Order {OrderId} operation {Operation} rejected because the expected row version is stale.",
                    order.Id,
                    operation);
                errors = [OrderServiceErrors.ConcurrencyConflict()];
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
        catch (Exception exception) when (FindExpectedConstraint(exception, expectedRace) is { } constraint)
        {
            await RollbackQuietlyAsync(transaction, orderId);
            orders.DiscardChanges();
            var errors = await ResolveRaceErrorsAsync(expectedRace!, cancellationToken);
            if (errors.Count == 0)
            {
                logger.LogError(exception, "Order {OrderId} operation {Operation} failed.", orderId, operation);
                throw;
            }

            LogLostRace(exception, orderId, operation, constraint, errors);
            return new LockedDraftOutcome(null, errors);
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
    /// yeni Draft). Kayıt <paramref name="expectedRace"/> kısıtlarından birini ihlal ederse rollback edilir ve
    /// çözümleyicinin hataları başarısız sonuç olarak döner. Diğer hatalarda rollback eder, tracker'ı temizler ve hatayı
    /// yeniden fırlatır.
    /// </summary>
    public async Task<ServiceResult<T>> ExecuteAsync<T>(
        string operation,
        Func<Task<T>> work,
        CancellationToken cancellationToken,
        ExpectedConstraintRace? expectedRace = null)
    {
        await using var transaction = await transactions.BeginAsync(cancellationToken);

        try
        {
            var result = await work();
            await transaction.CommitAsync(cancellationToken);
            return ServiceResult<T>.Success(result);
        }
        catch (OperationCanceledException)
        {
            await RollbackQuietlyAsync(transaction, orderId: 0);
            orders.DiscardChanges();
            throw;
        }
        catch (Exception exception) when (FindExpectedConstraint(exception, expectedRace) is { } constraint)
        {
            await RollbackQuietlyAsync(transaction, orderId: 0);
            orders.DiscardChanges();
            var errors = await ResolveRaceErrorsAsync(expectedRace!, cancellationToken);
            if (errors.Count == 0)
            {
                logger.LogError(exception, "Order operation {Operation} failed.", operation);
                throw;
            }

            LogLostRace(exception, orderId: null, operation, constraint, errors);
            return ServiceResult<T>.Failure(errors);
        }
        catch (Exception exception)
        {
            await RollbackQuietlyAsync(transaction, orderId: 0);
            logger.LogError(exception, "Order operation {Operation} failed.", operation);
            orders.DiscardChanges();
            throw;
        }
    }

    private PersistenceConstraint? FindExpectedConstraint(Exception exception, ExpectedConstraintRace? expectedRace)
    {
        return expectedRace is not null
            && orders.FindViolatedConstraint(exception) is { } constraint
            && expectedRace.Constraints.Contains(constraint)
                ? constraint
                : null;
    }

    // Çözümleyici rollback sonrasında güncel veriyi okur; okuduğu kayıtlar sonraki kayda taşınmasın diye bırakılır.
    private async Task<IReadOnlyList<ServiceError>> ResolveRaceErrorsAsync(
        ExpectedConstraintRace expectedRace,
        CancellationToken cancellationToken)
    {
        try
        {
            return await expectedRace.ResolveErrorsAsync(cancellationToken);
        }
        finally
        {
            orders.DiscardChanges();
        }
    }

    private void LogLostRace(
        Exception exception,
        int? orderId,
        string operation,
        PersistenceConstraint constraint,
        IReadOnlyList<ServiceError> errors)
    {
        foreach (var error in errors)
        {
            logger.LogWarning(
                exception,
                "Order {OrderId} operation {Operation} rejected with error code {ErrorCode} because constraint {Constraint} was violated after the pre-check.",
                orderId,
                operation,
                error.Code,
                constraint);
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
