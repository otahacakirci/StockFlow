using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Draft sipariş yaşam döngüsünün uygulama orkestrasyonu: girdiyi <see cref="OrderDraftValidator"/> ile doğrular,
/// kayıtları yükler ve kilitler, <see cref="Order"/> davranışını çağırır ve <see cref="OrderTransactionBoundary"/>
/// içinde kalıcılaştırır. İş kuralları aggregate'tedir; Service yalnız Domain sorgularından gelen ön kontrolleri tipli
/// <see cref="ServiceResult"/>'a çevirir, böylece normal akışta Domain exception'ı oluşmaz (DEC-018).
/// </summary>
internal sealed class OrderService(
    IOrderRepository orders,
    IProductRepository products,
    OrderDraftValidator draftValidator,
    OrderTransactionBoundary transactionBoundary,
    TimeProvider timeProvider,
    ILogger<OrderService> logger) : IOrderService
{
    // Ön kontrolden sonra, kayıttan önce silinebilen taraf ve kalem ürünü başvuruları (DEC-013, NFR-ERR-05).
    private static readonly IReadOnlySet<PersistenceConstraint> DraftReferenceConstraints = new HashSet<PersistenceConstraint>
    {
        PersistenceConstraint.OrderCustomerReference,
        PersistenceConstraint.OrderSupplierReference,
        PersistenceConstraint.OrderItemProductReference
    };

    public async Task<ServiceResult<OrderMutationResult>> CreateDraftAsync(
        OrderDraftRequest input,
        string createdByUserId,
        CancellationToken cancellationToken = default)
    {
        var validation = await draftValidator.ValidateNewAsync(input, createdByUserId, cancellationToken);
        if (!validation.IsSuccess)
        {
            LogRejectedDraft(orderId: null, validation.Errors);
            return ServiceResult<OrderMutationResult>.Failure(validation.Errors);
        }

        var draft = validation.Value!;
        var orderDate = timeProvider.GetUtcNow().UtcDateTime;

        // DEC-016: numara, siparişle aynı transaction'da kilitli tür + UTC yıl sayacından ayrılır; kayıt başarısız
        // olursa sayaç da geri alınır, böylece numara yalnız fiziksel silinen Draft'ta boşluk bırakır.
        var creation = await transactionBoundary.ExecuteAsync("create", async () =>
        {
            var type = draft.Party.Type;
            var sequence = await orders.ReserveNextOrderNumberSequenceAsync(type, orderDate.Year, cancellationToken);
            var created = Order.CreateDraft(
                draft.Party,
                OrderNumberFormat.Format(type, orderDate.Year, sequence),
                orderDate,
                createdByUserId,
                draft.Lines);

            orders.Add(created);
            await orders.SaveChangesAsync(cancellationToken);
            return created;
        }, cancellationToken, DraftReferenceRace(input));

        if (!creation.IsSuccess)
        {
            return ServiceResult<OrderMutationResult>.Failure(creation.Errors);
        }

        var order = creation.Value!;
        logger.LogInformation(
            "Draft order {OrderId} created with order number {OrderNumber} and {ItemCount} items.",
            order.Id,
            order.OrderNumber,
            order.Items.Count);
        return ServiceResult<OrderMutationResult>.Success(ToMutationResult(order));
    }

    public async Task<ServiceResult<OrderMutationResult>> UpdateDraftAsync(
        int orderId,
        OrderDraftRequest input,
        CancellationToken cancellationToken = default)
    {
        var outcome = await transactionBoundary.ExecuteOnLockedDraftAsync(orderId, input.RowVersion, "update", async order =>
        {
            await orders.LoadItemsAsync(order, cancellationToken);
            var validation = await draftValidator.ValidateChangeAsync(input, order, cancellationToken);
            if (!validation.IsSuccess)
            {
                LogRejectedDraft(order.Id, validation.Errors);
                return validation.Errors;
            }

            // Fiyat snapshot'ı ve toplam Domain'de; FK'lar Restrict olduğundan çıkarılan kalemler açıkça silinir.
            order.ChangeParty(validation.Value!.Party);
            foreach (var removedItem in order.ReplaceItems(validation.Value.Lines))
            {
                orders.RemoveItem(removedItem);
            }

            // Yalnız kalemler değişip toplam aynı kalsa da sipariş sürümü ilerler; bayat token taşıyan onay sayfası
            // görmediği kalemleri uygulayamaz (DEC-019).
            orders.MarkUpdated(order);
            return [];
        }, cancellationToken, DraftReferenceRace(input));

        if (outcome.Succeeded)
        {
            logger.LogInformation("Draft order {OrderId} updated with {ItemCount} items.", orderId, outcome.Order!.Items.Count);
        }

        return ToMutationResult(outcome);
    }

    public async Task<ServiceResult<OrderMutationResult>> ConfirmDraftAsync(
        int orderId,
        OrderDraftActionRequest input,
        CancellationToken cancellationToken = default)
    {
        var outcome = await transactionBoundary.ExecuteOnLockedDraftAsync(orderId, input.RowVersion, "confirm", async order =>
        {
            // DEC-008 kilit sırası: sipariş kilitli; kalem ürünleri artan Id sırasıyla kilitlenir.
            await orders.LoadItemsAsync(order, cancellationToken);
            await products.LockForUpdateAsync(order.Items.Select(item => item.ProductId), cancellationToken);

            // Domain uygulanamayan bütün kalemleri hiçbir şeyi değiştirmeden raporlar (FR-STOCK-04, BR-ATOM-01).
            var violations = order.FindConfirmationStockViolations();
            if (violations.Count > 0)
            {
                return violations.Select(violation => StockViolationError(order.Id, violation)).ToList();
            }

            order.Confirm(timeProvider.GetUtcNow().UtcDateTime);
            return [];
        }, cancellationToken);

        if (outcome.Succeeded)
        {
            LogConfirmation(outcome.Order!);
        }

        return ToMutationResult(outcome);
    }

    public async Task<ServiceResult<OrderMutationResult>> CancelDraftAsync(
        int orderId,
        OrderDraftActionRequest input,
        CancellationToken cancellationToken = default)
    {
        var outcome = await transactionBoundary.ExecuteOnLockedDraftAsync(orderId, input.RowVersion, "cancel", order =>
        {
            order.Cancel();
            return Task.FromResult<IReadOnlyList<ServiceError>>([]);
        }, cancellationToken);

        if (outcome.Succeeded)
        {
            logger.LogInformation("Draft order {OrderId} cancelled.", orderId);
        }

        return ToMutationResult(outcome);
    }

    public async Task<ServiceResult> DeleteDraftAsync(
        int orderId,
        OrderDraftActionRequest input,
        CancellationToken cancellationToken = default)
    {
        var outcome = await transactionBoundary.ExecuteOnLockedDraftAsync(orderId, input.RowVersion, "delete", async order =>
        {
            if (await orders.HasStockMovementsAsync(order.Id, cancellationToken))
            {
                logger.LogWarning("Draft order {OrderId} deletion rejected because stock movements exist.", order.Id);
                return [OrderServiceErrors.DraftHasStockMovements()];
            }

            order.EnsureDeletable();
            await orders.LoadItemsAsync(order, cancellationToken);
            orders.Remove(order);
            return [];
        }, cancellationToken);

        if (!outcome.Succeeded)
        {
            return ServiceResult.Failure(outcome.Errors);
        }

        logger.LogInformation("Draft order {OrderId} deleted.", orderId);
        return ServiceResult.Success();
    }

    // Yarışın sonucu ön kontrolle aynıdır: rollback sonrasında bulunamayan taraf/ürün alan hatalarıyla raporlanır.
    private ExpectedConstraintRace DraftReferenceRace(OrderDraftRequest input)
    {
        return new ExpectedConstraintRace(
            DraftReferenceConstraints,
            cancellationToken => draftValidator.FindMissingReferencesAsync(input, cancellationToken));
    }

    private ServiceError StockViolationError(int orderId, OrderStockViolation violation)
    {
        var error = OrderServiceErrors.FromStockViolation(violation);
        logger.LogWarning(
            "Order {OrderId} confirmation stock check rejected with error code {ErrorCode} for product {ProductId}: requested {RequestedQuantity}, available {AvailableQuantity}.",
            orderId,
            error.Code,
            violation.Item.ProductId,
            violation.Item.Quantity,
            violation.Item.Product.StockQuantity);
        return error;
    }

    private void LogConfirmation(Order order)
    {
        foreach (var movement in order.StockMovements)
        {
            logger.LogInformation(
                "Order {OrderId} committed stock movement {MovementType} for product {ProductId}, quantity {Quantity}, new stock {StockQuantity}.",
                order.Id,
                movement.Type,
                movement.ProductId,
                movement.Quantity,
                movement.Product.StockQuantity);
        }

        logger.LogInformation(
            "Order {OrderId} confirmed as {OrderType} with {MovementCount} stock movements.",
            order.Id,
            order.Type,
            order.StockMovements.Count);
    }

    private void LogRejectedDraft(int? orderId, IReadOnlyList<ServiceError> errors)
    {
        foreach (var error in errors)
        {
            logger.LogWarning("Draft order {OrderId} write rejected with error code {ErrorCode}.", orderId, error.Code);
        }
    }

    private static ServiceResult<OrderMutationResult> ToMutationResult(LockedDraftOutcome outcome)
    {
        return outcome.Succeeded
            ? ServiceResult<OrderMutationResult>.Success(ToMutationResult(outcome.Order!))
            : ServiceResult<OrderMutationResult>.Failure(outcome.Errors);
    }

    private static OrderMutationResult ToMutationResult(Order order)
    {
        return new OrderMutationResult(order.Id, order.OrderNumber, order.Status, order.TotalAmount);
    }
}
