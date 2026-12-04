using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Domain.Entities;

namespace StockFlow.Tests.Services;

// DEC-019 / BR-CONC-07, AC-24: Draft düzenleme ve eylem istekleri sayfanın açıldığı andaki satır sürümünü taşır; kayıt o
// andan sonra değiştiyse istek kalıcı hiçbir değişiklik yapmadan Conflict alır.
public sealed partial class OrderServiceTests
{
    public static TheoryData<string> DraftMutations()
    {
        return new TheoryData<string>("update", "confirm", "cancel", "delete");
    }

    [Theory]
    [MemberData(nameof(DraftMutations))]
    public async Task DraftMutation_WhenOrderChangedAfterPageWasOpened_ReturnsConflictWithoutPersistentChanges(
        string operation)
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 2), (seed.SecondProductId, 1)));
        var staleVersion = (await OpenedActionAsync(orderId)).RowVersion;

        // Başka bir kullanıcı sayfa açıldıktan sonra taslağın kalemlerini değiştirir.
        await using (var otherUserContext = CreateDbContext())
        {
            AssertSuccess(await CreateService(otherUserContext).UpdateDraftAsync(
                orderId,
                await OpenedEditAsync(orderId, SaleInput(seed, (seed.FirstProductId, 4)))));
        }

        var before = await ReadStateAsync(orderId);

        await using (var staleContext = CreateDbContext())
        {
            var error = await ExecuteDraftMutationAsync(
                CreateService(staleContext),
                operation,
                orderId,
                staleVersion,
                SaleInput(seed, (seed.ThirdProductId, 1)));

            AssertConflict(error);
            Assert.Empty(staleContext.ChangeTracker.Entries());
        }

        var after = await ReadStateAsync(orderId);
        AssertStateUnchanged(before, after);
        Assert.Equal(OrderStatus.Draft, after.Status);
        Assert.Equal([(seed.FirstProductId, 4, 12.50m)], after.Items);
    }

    [Theory]
    [MemberData(nameof(DraftMutations))]
    public async Task DraftMutation_WhenRowVersionIsMissingOrMalformed_ReturnsConflictWithoutPersistentChanges(
        string operation)
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 2)));
        var before = await ReadStateAsync(orderId);

        foreach (var token in new[] { null, string.Empty, "not-a-row-version" })
        {
            await using var dbContext = CreateDbContext();
            var error = await ExecuteDraftMutationAsync(
                CreateService(dbContext),
                operation,
                orderId,
                token,
                SaleInput(seed, (seed.ThirdProductId, 1)));

            AssertConflict(error);
        }

        AssertStateUnchanged(before, await ReadStateAsync(orderId));
    }

    [Fact]
    public async Task UpdateDraftAsync_WhenItemsAreResubmittedUnchanged_AdvancesRowVersionAndStalesOpenedPages()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 2)));
        var openedConfirmPage = await OpenedActionAsync(orderId);
        var before = await ReadStateAsync(orderId);

        // Toplam ve taraf aynı kalsa da başarılı düzenleme sipariş sürümünü ilerletir; aksi hâlde yalnız kalemleri
        // değişen taslak eski token'la onaylanabilirdi.
        await using (var updateContext = CreateDbContext())
        {
            AssertSuccess(await CreateService(updateContext).UpdateDraftAsync(
                orderId,
                await OpenedEditAsync(orderId, SaleInput(seed, (seed.FirstProductId, 2)))));
        }

        var afterUpdate = await ReadStateAsync(orderId);
        Assert.Equal(before.TotalAmount, afterUpdate.TotalAmount);
        Assert.Equal(before.Items, afterUpdate.Items);
        Assert.NotEqual(before.RowVersion, afterUpdate.RowVersion);

        await using (var confirmContext = CreateDbContext())
        {
            AssertConflict((await CreateService(confirmContext).ConfirmDraftAsync(orderId, openedConfirmPage)).Error);
        }

        AssertStateUnchanged(afterUpdate, await ReadStateAsync(orderId));
    }

    [Fact]
    public async Task ConfirmDraftAsync_WhenPageIsReopenedAfterConflict_ConfirmsCurrentItems()
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 2)));
        var openedConfirmPage = await OpenedActionAsync(orderId);
        await using (var updateContext = CreateDbContext())
        {
            AssertSuccess(await CreateService(updateContext).UpdateDraftAsync(
                orderId,
                await OpenedEditAsync(orderId, SaleInput(seed, (seed.SecondProductId, 3)))));
        }

        await using (var staleContext = CreateDbContext())
        {
            AssertConflict((await CreateService(staleContext).ConfirmDraftAsync(orderId, openedConfirmPage)).Error);
        }

        // Güncel sayfa yeni token'ı taşır; onay kullanıcının gördüğü güncel kalemleri uygular.
        await using (var confirmContext = CreateDbContext())
        {
            var confirmed = AssertSuccess(await CreateService(confirmContext).ConfirmDraftAsync(
                orderId,
                await OpenedActionAsync(orderId)));
            Assert.Equal(OrderStatus.Confirmed, confirmed.Status);
        }

        var state = await ReadStateAsync(orderId);
        Assert.Equal([(seed.SecondProductId, 3, 7.25m)], state.Items);
        Assert.Equal([10, 2, 8], state.Stocks);
    }

    [Theory]
    [InlineData(OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task DraftMutation_WhenOrderBecameTerminalAfterPageWasOpened_ReportsTerminalStatusNotConflict(
        OrderStatus status)
    {
        var seed = await SeedAsync();
        var orderId = await CreateDraftAsync(SaleInput(seed, (seed.FirstProductId, 2)));
        var openedPage = await OpenedActionAsync(orderId);
        await using (var transitionContext = CreateDbContext())
        {
            var service = CreateService(transitionContext);
            var transition = status == OrderStatus.Confirmed
                ? await service.ConfirmDraftAsync(orderId, openedPage)
                : await service.CancelDraftAsync(orderId, openedPage);
            Assert.Equal(status, AssertSuccess(transition).Status);
        }

        var before = await ReadStateAsync(orderId);

        // Terminal durum sürümden önce, kilit altında denetlenir ve BusinessRule kalır (BR-CONC-06).
        await using (var staleContext = CreateDbContext())
        {
            AssertFailure(
                await CreateService(staleContext).ConfirmDraftAsync(orderId, openedPage),
                ServiceErrorCategory.BusinessRule,
                OrderServiceErrorCodes.OrderNotDraft);
        }

        AssertStateUnchanged(before, await ReadStateAsync(orderId));
    }

    private static async Task<ServiceError?> ExecuteDraftMutationAsync(
        OrderService service,
        string operation,
        int orderId,
        string? rowVersion,
        OrderDraftRequest updateInput)
    {
        var action = new OrderDraftActionRequest { RowVersion = rowVersion };
        return operation switch
        {
            "update" => (await service.UpdateDraftAsync(orderId, updateInput with { RowVersion = rowVersion })).Error,
            "confirm" => (await service.ConfirmDraftAsync(orderId, action)).Error,
            "cancel" => (await service.CancelDraftAsync(orderId, action)).Error,
            "delete" => (await service.DeleteDraftAsync(orderId, action)).Error,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
    }

    private static void AssertConflict(ServiceError? error)
    {
        Assert.NotNull(error);
        Assert.Equal(ServiceErrorCategory.Conflict, error.Category);
        Assert.Equal(OrderServiceErrorCodes.ConcurrencyConflict, error.Code);
    }
}
