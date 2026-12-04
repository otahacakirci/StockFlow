using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;

namespace StockFlow.Tests.Services;

// DEC-008 / AC-11, AC-12: eşzamanlı onay, çift onay ve Draft mutasyonlarının sipariş kilidiyle serileşmesi.
public sealed partial class OrderServiceTests
{
    private static readonly TimeSpan RendezvousTimeout = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task ConfirmDraftAsync_WhenTwoSalesForSameProductConfirmConcurrently_DoesNotOversell()
    {
        var seed = await SeedAsync();
        var firstOrderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 7)));
        var secondOrderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 7)));
        var firstAction = await OpenedActionAsync(firstOrderId);
        var secondAction = await OpenedActionAsync(secondOrderId);
        var rendezvous = new SavingChangesRendezvous(participantCount: 2, RendezvousTimeout);

        ServiceResult<OrderMutationResult>[] results;
        await using (var firstContext = CreateDbContext(rendezvous.CreateInterceptor()))
        await using (var secondContext = CreateDbContext(rendezvous.CreateInterceptor()))
        {
            results = await Task.WhenAll(
                Task.Run(() => CreateService(firstContext).ConfirmDraftAsync(firstOrderId, firstAction)),
                Task.Run(() => CreateService(secondContext).ConfirmDraftAsync(secondOrderId, secondAction)));
        }

        var winner = AssertSuccess(Assert.Single(results, result => result.IsSuccess));
        AssertFailure(
            Assert.Single(results, result => !result.IsSuccess),
            ServiceErrorCategory.BusinessRule,
            OrderServiceErrorCodes.InsufficientStock);
        // Kaybeden taraf kilidi bekleyip güncel stoğu gördüğü için hiç yazma aşamasına gelmez.
        Assert.Equal(1, rendezvous.ArrivedCount);

        var loserOrderId = winner.OrderId == firstOrderId ? secondOrderId : firstOrderId;
        await using var verificationContext = CreateDbContext();
        Assert.Equal(3, await GetStockAsync(verificationContext, seed.FirstProductId));
        var movement = Assert.Single(await OrderMovements(verificationContext).ToListAsync());
        Assert.Equal(winner.OrderId, movement.OrderId);
        Assert.Equal(7, movement.Quantity);
        Assert.Equal(StockMovementType.SaleOut, movement.Type);
        Assert.Equal(OrderStatus.Confirmed, await GetStatusAsync(verificationContext, winner.OrderId));
        Assert.Equal(OrderStatus.Draft, await GetStatusAsync(verificationContext, loserOrderId));
    }

    [Fact]
    public async Task ConfirmDraftAsync_WhenSameDraftConfirmedConcurrently_ConfirmsOnlyOnce()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 4),
            (seed.SecondProductId, 2)));
        // İki yönetici onay sayfasını aynı anda açmıştır: iki istek de aynı satır sürümünü taşır.
        var action = await OpenedActionAsync(orderId);
        var rendezvous = new SavingChangesRendezvous(participantCount: 2, RendezvousTimeout);

        ServiceResult<OrderMutationResult>[] results;
        await using (var firstContext = CreateDbContext(rendezvous.CreateInterceptor()))
        await using (var secondContext = CreateDbContext(rendezvous.CreateInterceptor()))
        {
            results = await Task.WhenAll(
                Task.Run(() => CreateService(firstContext).ConfirmDraftAsync(orderId, action)),
                Task.Run(() => CreateService(secondContext).ConfirmDraftAsync(orderId, action)));
        }

        Assert.Equal(OrderStatus.Confirmed, AssertSuccess(Assert.Single(results, result => result.IsSuccess)).Status);
        AssertFailure(
            Assert.Single(results, result => !result.IsSuccess),
            ServiceErrorCategory.BusinessRule,
            OrderServiceErrorCodes.OrderNotDraft);
        Assert.Equal(1, rendezvous.ArrivedCount);

        await using var verificationContext = CreateDbContext();
        Assert.Equal(OrderStatus.Confirmed, await GetStatusAsync(verificationContext, orderId));
        Assert.Equal(6, await GetStockAsync(verificationContext, seed.FirstProductId));
        Assert.Equal(3, await GetStockAsync(verificationContext, seed.SecondProductId));
        var movements = await OrderMovements(verificationContext).ToListAsync();
        Assert.Equal(2, movements.Count);
        Assert.All(movements, movement => Assert.Equal(orderId, movement.OrderId));
    }

    [Fact]
    public async Task ConfirmDraftAsync_WhenOrdersListSharedProductsInReverseOrder_LocksDeterministicallyAndConfirmsBoth()
    {
        var seed = await SeedAsync();
        var firstOrderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 2),
            (seed.SecondProductId, 1)));
        var secondOrderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.SecondProductId, 1),
            (seed.FirstProductId, 2)));
        var firstAction = await OpenedActionAsync(firstOrderId);
        var secondAction = await OpenedActionAsync(secondOrderId);
        var rendezvous = new SavingChangesRendezvous(participantCount: 2, RendezvousTimeout);

        ServiceResult<OrderMutationResult>[] results;
        await using (var firstContext = CreateDbContext(rendezvous.CreateInterceptor()))
        await using (var secondContext = CreateDbContext(rendezvous.CreateInterceptor()))
        {
            results = await Task.WhenAll(
                Task.Run(() => CreateService(firstContext).ConfirmDraftAsync(firstOrderId, firstAction)),
                Task.Run(() => CreateService(secondContext).ConfirmDraftAsync(secondOrderId, secondAction)));
        }

        // Artan Id sırasıyla kilitlendiği için deadlock (ve dolayısıyla Conflict) oluşmaz.
        Assert.All(results, result => Assert.Equal(OrderStatus.Confirmed, AssertSuccess(result).Status));

        await using var verificationContext = CreateDbContext();
        Assert.Equal(6, await GetStockAsync(verificationContext, seed.FirstProductId));
        Assert.Equal(3, await GetStockAsync(verificationContext, seed.SecondProductId));
        Assert.Equal(4, await OrderMovements(verificationContext).CountAsync());
    }

    [Fact]
    public async Task CancelAndConfirm_WhenRunConcurrently_OnlyOneTerminalTransitionPersists()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 3)));
        var action = await OpenedActionAsync(orderId);
        var rendezvous = new SavingChangesRendezvous(participantCount: 2, RendezvousTimeout);

        ServiceResult<OrderMutationResult> confirmResult;
        ServiceResult<OrderMutationResult> cancelResult;
        await using (var confirmContext = CreateDbContext(rendezvous.CreateInterceptor()))
        await using (var cancelContext = CreateDbContext(rendezvous.CreateInterceptor()))
        {
            var confirmTask = Task.Run(() => CreateService(confirmContext).ConfirmDraftAsync(orderId, action));
            var cancelTask = Task.Run(() => CreateService(cancelContext).CancelDraftAsync(orderId, action));
            await Task.WhenAll(confirmTask, cancelTask);
            confirmResult = await confirmTask;
            cancelResult = await cancelTask;
        }

        Assert.NotEqual(confirmResult.IsSuccess, cancelResult.IsSuccess);
        AssertFailure(
            confirmResult.IsSuccess ? cancelResult : confirmResult,
            ServiceErrorCategory.BusinessRule,
            OrderServiceErrorCodes.OrderNotDraft);

        await using var verificationContext = CreateDbContext();
        var status = await GetStatusAsync(verificationContext, orderId);
        var movementCount = await OrderMovements(verificationContext).CountAsync();
        var stock = await GetStockAsync(verificationContext, seed.FirstProductId);
        if (confirmResult.IsSuccess)
        {
            Assert.Equal(OrderStatus.Confirmed, status);
            Assert.Equal(1, movementCount);
            Assert.Equal(7, stock);
        }
        else
        {
            Assert.Equal(OrderStatus.Cancelled, status);
            Assert.Equal(0, movementCount);
            Assert.Equal(10, stock);
        }
    }

    [Fact]
    public async Task UpdateDraftAndConfirm_WhenRunConcurrently_ConfirmNeverAppliesItemsItDidNotSee()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 2)));
        // Düzenleme formu ve onay sayfası aynı sürümle açılmıştır (DEC-019).
        var action = await OpenedActionAsync(orderId);
        var edit = await OpenedEditAsync(orderId, SaleInput(seed, (seed.ThirdProductId, 3), (seed.SecondProductId, 1)));
        var rendezvous = new SavingChangesRendezvous(participantCount: 2, RendezvousTimeout);

        ServiceResult<OrderMutationResult> confirmResult;
        ServiceResult<OrderMutationResult> updateResult;
        await using (var confirmContext = CreateDbContext(rendezvous.CreateInterceptor()))
        await using (var updateContext = CreateDbContext(rendezvous.CreateInterceptor()))
        {
            var confirmTask = Task.Run(() => CreateService(confirmContext).ConfirmDraftAsync(orderId, action));
            var updateTask = Task.Run(() => CreateService(updateContext).UpdateDraftAsync(orderId, edit));
            await Task.WhenAll(confirmTask, updateTask);
            confirmResult = await confirmTask;
            updateResult = await updateTask;
        }

        // Onay önce kilitlerse güncelleme terminal durumla reddedilir; güncelleme önce kilitlerse onay, görmediği
        // kalemleri uygulamak yerine bayat sürümle Conflict alır ve sipariş yeni kalemleriyle Draft kalır.
        Assert.NotEqual(confirmResult.IsSuccess, updateResult.IsSuccess);
        if (confirmResult.IsSuccess)
        {
            AssertFailure(updateResult, ServiceErrorCategory.BusinessRule, OrderServiceErrorCodes.OrderNotDraft);
        }
        else
        {
            AssertFailure(confirmResult, ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict);
        }

        await using var verificationContext = CreateDbContext();
        var persistedItems = await verificationContext.OrderItems
            .Where(item => item.OrderId == orderId)
            .OrderBy(item => item.ProductId)
            .Select(item => new { item.ProductId, item.Quantity })
            .ToListAsync();
        var movements = await verificationContext.StockMovements
            .Where(movement => movement.OrderId == orderId)
            .OrderBy(movement => movement.ProductId)
            .Select(movement => new { movement.ProductId, movement.Quantity })
            .ToListAsync();
        var expectedStocks = new Dictionary<int, int>
        {
            [seed.FirstProductId] = 10,
            [seed.SecondProductId] = 5,
            [seed.ThirdProductId] = 8
        };
        if (confirmResult.IsSuccess)
        {
            Assert.Equal(OrderStatus.Confirmed, await GetStatusAsync(verificationContext, orderId));
            Assert.Equal([new { ProductId = seed.FirstProductId, Quantity = 2 }], persistedItems);
            Assert.Equal(persistedItems, movements);
            expectedStocks[seed.FirstProductId] -= 2;
        }
        else
        {
            Assert.Equal(OrderStatus.Draft, await GetStatusAsync(verificationContext, orderId));
            Assert.Equal(
                [
                    new { ProductId = seed.SecondProductId, Quantity = 1 },
                    new { ProductId = seed.ThirdProductId, Quantity = 3 }
                ],
                persistedItems);
            Assert.Empty(movements);
        }

        foreach (var (productId, expectedStock) in expectedStocks)
        {
            Assert.Equal(expectedStock, await GetStockAsync(verificationContext, productId));
        }

        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);
    }

    [Theory]
    [InlineData("confirm")]
    [InlineData("update")]
    [InlineData("cancel")]
    [InlineData("delete")]
    public async Task DraftMutation_WhenRowVersionConflictOccursOnSave_ReturnsConflictWithoutPersistentChanges(
        string operation)
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(
            seed,
            (seed.FirstProductId, 2),
            (seed.SecondProductId, 1)));

        await using (var conflictingContext = CreateDbContext(new ThrowConcurrencyConflictOnSaveInterceptor()))
        {
            var service = CreateService(conflictingContext);
            var error = operation switch
            {
                "confirm" => (await service.ConfirmDraftAsync(orderId, await OpenedActionAsync(orderId))).Error,
                "update" => (await service.UpdateDraftAsync(
                    orderId,
                    await OpenedEditAsync(orderId, PurchaseInput(seed, (seed.ThirdProductId, 4))))).Error,
                "cancel" => (await service.CancelDraftAsync(orderId, await OpenedActionAsync(orderId))).Error,
                "delete" => (await service.DeleteDraftAsync(orderId, await OpenedActionAsync(orderId))).Error,
                _ => throw new ArgumentOutOfRangeException(nameof(operation))
            };

            Assert.NotNull(error);
            Assert.Equal(ServiceErrorCategory.Conflict, error.Category);
            Assert.Equal(OrderServiceErrorCodes.ConcurrencyConflict, error.Code);
            Assert.Empty(conflictingContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        var order = await verificationContext.Orders
            .Include(candidate => candidate.Items)
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == orderId);
        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(OrderType.Sale, order.Type);
        Assert.Equal(
            [(seed.FirstProductId, 2), (seed.SecondProductId, 1)],
            order.Items
                .OrderBy(item => item.ProductId)
                .Select(item => (item.ProductId, item.Quantity))
                .ToList());
        Assert.Equal(10, await GetStockAsync(verificationContext, seed.FirstProductId));
        Assert.Equal(5, await GetStockAsync(verificationContext, seed.SecondProductId));
        Assert.False(await OrderMovements(verificationContext).AnyAsync());
    }

    private static Task<int> GetStockAsync(ApplicationDbContext dbContext, int productId)
    {
        return dbContext.Products
            .Where(product => product.Id == productId)
            .Select(product => product.StockQuantity)
            .SingleAsync();
    }

    private static Task<OrderStatus> GetStatusAsync(ApplicationDbContext dbContext, int orderId)
    {
        return dbContext.Orders
            .Where(order => order.Id == orderId)
            .Select(order => order.Status)
            .SingleAsync();
    }

    /// <summary>
    /// İki bağlamın kayıt aşamasında buluşmasını zaman aşımıyla bekler. Kilitsiz bir uygulamada iki işlem de okumayı
    /// bitirip burada buluşur ve aynı anda yazar (testler kırmızı olur); kilitli uygulamada ikinci işlem SQL kilidinde
    /// beklediği için ilk işlem zaman aşımından sonra tek başına devam eder.
    /// </summary>
    private sealed class SavingChangesRendezvous(int participantCount, TimeSpan timeout)
    {
        private readonly TaskCompletionSource allArrived =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int arrivedCount;
        private int waitingCount;
        private int maxWaitingCount;

        public int ArrivedCount => Volatile.Read(ref arrivedCount);

        /// <summary>
        /// Kayıt aşamasında aynı anda bekleyen en yüksek bağlam sayısı. İki işlem de kaydediyor ama kilit onları
        /// seri çalıştırıyorsa 1 kalır.
        /// </summary>
        public int MaxWaitingCount => Volatile.Read(ref maxWaitingCount);

        public SaveChangesInterceptor CreateInterceptor()
        {
            return new RendezvousInterceptor(this);
        }

        private async Task ArriveAndWaitAsync(CancellationToken cancellationToken)
        {
            var waiting = Interlocked.Increment(ref waitingCount);
            int observedMax;
            do
            {
                observedMax = Volatile.Read(ref maxWaitingCount);
            }
            while (waiting > observedMax
                   && Interlocked.CompareExchange(ref maxWaitingCount, waiting, observedMax) != observedMax);

            try
            {
                if (Interlocked.Increment(ref arrivedCount) >= participantCount)
                {
                    allArrived.TrySetResult();
                }

                await Task.WhenAny(allArrived.Task, Task.Delay(timeout, cancellationToken));
            }
            finally
            {
                Interlocked.Decrement(ref waitingCount);
            }
        }

        private sealed class RendezvousInterceptor(SavingChangesRendezvous rendezvous)
            : SaveChangesInterceptor
        {
            public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
                DbContextEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
            {
                await rendezvous.ArriveAndWaitAsync(cancellationToken);
                return result;
            }
        }
    }

    private sealed class ThrowConcurrencyConflictOnSaveInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            throw new DbUpdateConcurrencyException("Test satır sürümü çakışması.");
        }
    }
}
