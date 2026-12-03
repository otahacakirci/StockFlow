using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;
using StockFlow.Web.Services.Orders;

namespace StockFlow.Tests.Services;

// DEC-016 / AC-17, AC-18: tür + UTC yıl sayacından sıralı, benzersiz ve boşluksuz sipariş numarası.
public sealed partial class OrderServiceTests
{
    [Fact]
    public async Task CreateDraftAsync_NumbersSaleAndPurchaseIndependentlyWithinYear()
    {
        var seed = await SeedAsync();

        var numbers = new List<string>();
        await using (var dbContext = CreateDbContext())
        {
            var service = CreateService(dbContext);
            foreach (var input in new[]
                     {
                         SaleInput(seed, (seed.FirstProductId, 1)),
                         SaleInput(seed, (seed.FirstProductId, 1)),
                         PurchaseInput(seed, (seed.SecondProductId, 1)),
                         SaleInput(seed, (seed.FirstProductId, 1))
                     })
            {
                numbers.Add(AssertSuccess(await service.CreateDraftAsync(input, CreatorUserId)).OrderNumber);
            }
        }

        Assert.Equal(["SO-2026-00001", "SO-2026-00002", "PO-2026-00001", "SO-2026-00003"], numbers);

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            [(OrderType.Sale, 2026, 3), (OrderType.Purchase, 2026, 1)],
            await LoadCountersAsync(verificationContext));
        Assert.Equal(
            numbers.Order(StringComparer.Ordinal),
            (await verificationContext.Orders.Select(order => order.OrderNumber).ToListAsync())
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task CreateDraftAsync_WhenUtcYearChanges_RestartsSequenceForNewYear()
    {
        var seed = await SeedAsync();
        var lastMomentOf2026 = new TestTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero));
        // Yerel saatle 1 Ocak olsa da UTC hâlâ 2026'dır; yıl UTC'den alınır.
        var localNewYearUtc2026 = new TestTimeProvider(new DateTimeOffset(2027, 1, 1, 1, 30, 0, TimeSpan.FromHours(3)));
        var firstMomentOf2027 = new TestTimeProvider(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var results = new List<(string Number, DateTime OrderDate)>();
        foreach (var timeProvider in new TimeProvider[] { lastMomentOf2026, localNewYearUtc2026, firstMomentOf2027, firstMomentOf2027 })
        {
            await using var dbContext = CreateDbContext();
            var created = AssertSuccess(await CreateService(dbContext, timeProvider)
                .CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 1)), CreatorUserId));
            var orderDate = await dbContext.Orders
                .Where(order => order.Id == created.OrderId)
                .Select(order => order.OrderDate)
                .SingleAsync();
            results.Add((created.OrderNumber, orderDate));
        }

        Assert.Equal(
            ["SO-2026-00001", "SO-2026-00002", "SO-2027-00001", "SO-2027-00002"],
            results.Select(result => result.Number));
        Assert.Equal(2026, results[1].OrderDate.Year);
        Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0), results[2].OrderDate);

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            [(OrderType.Sale, 2026, 2), (OrderType.Sale, 2027, 2)],
            await LoadCountersAsync(verificationContext));
    }

    [Fact]
    public async Task CreateDraftAsync_WhenValidationFails_DoesNotConsumeNumber()
    {
        var seed = await SeedAsync();

        await using (var dbContext = CreateDbContext())
        {
            var service = CreateService(dbContext);
            var rejected = await service.CreateDraftAsync(
                SaleInput(seed, (seed.FirstProductId, 0)),
                CreatorUserId);
            Assert.False(rejected.IsSuccess);
            Assert.Equal(ServiceErrorCategory.Validation, rejected.Error!.Category);

            var created = AssertSuccess(await service.CreateDraftAsync(
                SaleInput(seed, (seed.FirstProductId, 1)),
                CreatorUserId));
            Assert.Equal("SO-2026-00001", created.OrderNumber);
        }

        await using var verificationContext = CreateDbContext();
        Assert.Equal([(OrderType.Sale, 2026, 1)], await LoadCountersAsync(verificationContext));
    }

    [Fact]
    public async Task CreateDraftAsync_WhenPersistenceFails_RollsBackOrderAndCounter()
    {
        var seed = await SeedAsync();

        await using (var failingContext = CreateDbContext(new ThrowAfterSaveChangesInterceptor()))
        {
            await Assert.ThrowsAsync<TestPersistenceException>(() => CreateService(failingContext)
                .CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 1)), CreatorUserId));
            Assert.Empty(failingContext.ChangeTracker.Entries());
        }

        await using (var verificationContext = CreateDbContext())
        {
            Assert.False(await verificationContext.Orders.AnyAsync());
            Assert.False(await verificationContext.OrderItems.AnyAsync());
            Assert.Empty(await LoadCountersAsync(verificationContext));
        }

        // Geri alınan numara yeniden kullanılır: sıra boşluksuz kalır.
        await using var dbContext = CreateDbContext();
        var created = AssertSuccess(await CreateService(dbContext)
            .CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 1)), CreatorUserId));
        Assert.Equal("SO-2026-00001", created.OrderNumber);
    }

    [Fact]
    public async Task CreateDraftAsync_WhenTwoDraftsCreatedConcurrently_AssignsDistinctNumbers()
    {
        var seed = await SeedAsync();
        var rendezvous = new SavingChangesRendezvous(participantCount: 2, RendezvousTimeout);

        ServiceResult<OrderMutationResult>[] results;
        await using (var firstContext = CreateDbContext(rendezvous.CreateInterceptor()))
        await using (var secondContext = CreateDbContext(rendezvous.CreateInterceptor()))
        {
            results = await Task.WhenAll(
                Task.Run(() => CreateService(firstContext)
                    .CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 1)), CreatorUserId)),
                Task.Run(() => CreateService(secondContext)
                    .CreateDraftAsync(SaleInput(seed, (seed.SecondProductId, 1)), CreatorUserId)));
        }

        // İki işlem de kaydeder; ama sayaç kilidi ikinciyi ilkinin commit'ine kadar beklettiği için kayıt aşamasında
        // hiçbir an birlikte beklemezler. Kilitsiz bir sayaçta ikisi buluşup aynı numarayı yazmaya çalışırdı.
        Assert.Equal(2, rendezvous.ArrivedCount);
        Assert.Equal(1, rendezvous.MaxWaitingCount);
        Assert.Equal(
            ["SO-2026-00001", "SO-2026-00002"],
            results.Select(result => AssertSuccess(result).OrderNumber).Order(StringComparer.Ordinal));

        await using var verificationContext = CreateDbContext();
        Assert.Equal(2, await verificationContext.Orders.CountAsync());
        Assert.Equal([(OrderType.Sale, 2026, 2)], await LoadCountersAsync(verificationContext));
    }

    [Fact]
    public async Task CreateDraftAsync_WhenManyDraftsCreatedInParallel_NumbersAreUniqueAndContiguous()
    {
        const int saleCount = 8;
        const int purchaseCount = 4;
        var seed = await SeedAsync();

        var tasks = Enumerable.Range(0, saleCount + purchaseCount)
            .Select(index => Task.Run(async () =>
            {
                await using var dbContext = CreateDbContext();
                var input = index < saleCount
                    ? SaleInput(seed, (seed.FirstProductId, 1))
                    : PurchaseInput(seed, (seed.SecondProductId, 1));
                return AssertSuccess(await CreateService(dbContext).CreateDraftAsync(input, CreatorUserId)).OrderNumber;
            }))
            .ToArray();
        var numbers = await Task.WhenAll(tasks);

        Assert.Equal(numbers.Length, numbers.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
            Enumerable.Range(1, saleCount).Select(sequence => $"SO-2026-{sequence:D5}"),
            numbers.Where(number => number.StartsWith("SO-", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal(
            Enumerable.Range(1, purchaseCount).Select(sequence => $"PO-2026-{sequence:D5}"),
            numbers.Where(number => number.StartsWith("PO-", StringComparison.Ordinal)).Order(StringComparer.Ordinal));

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            [(OrderType.Sale, 2026, saleCount), (OrderType.Purchase, 2026, purchaseCount)],
            await LoadCountersAsync(verificationContext));
        Assert.False(await verificationContext.StockMovements.AnyAsync());
    }

    private static async Task<List<(OrderType Type, int Year, int LastValue)>> LoadCountersAsync(
        ApplicationDbContext dbContext)
    {
        var counters = await dbContext.OrderNumberCounters
            .AsNoTracking()
            .OrderBy(counter => counter.Type)
            .ThenBy(counter => counter.Year)
            .Select(counter => new { counter.Type, counter.Year, counter.LastValue })
            .ToListAsync();

        return counters.Select(counter => (counter.Type, counter.Year, counter.LastValue)).ToList();
    }
}
