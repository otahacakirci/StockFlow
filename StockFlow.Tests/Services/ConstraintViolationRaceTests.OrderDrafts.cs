using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.Application.Common;
using StockFlow.Application.Customers;
using StockFlow.Application.Orders;
using StockFlow.Application.Products;
using StockFlow.Application.Suppliers;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Infrastructure.Identity;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Services;

/// <summary>
/// Draft oluşturma ve düzenlemede ön kontrol geçtikten sonra, kayıttan hemen önce taraf veya kalem ürünü silinir
/// (AC-13, NFR-ERR-05). Sonuç ön kontrolle aynı alan hatasıdır; sipariş, sayaç, stok ve defter değişmez.
/// </summary>
public sealed partial class ConstraintViolationRaceTests
{
    private const string DraftCreatorUserId = "constraint-race-user";
    private const int KeptProductStock = 5;

    [Theory]
    [InlineData(OrderType.Sale)]
    [InlineData(OrderType.Purchase)]
    public async Task OrderCreate_WhenPartyIsDeletedAfterPreCheck_ReturnsPartyNotFoundOnPartyField(OrderType type)
    {
        var seed = await SeedDraftCatalogAsync();
        var racingPartyId = type == OrderType.Sale ? seed.CustomerId : seed.SupplierId;
        var race = Race<Order>(EntityState.Added, () => DeletePartyAsync(type, racingPartyId));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateOrderService(dbContext).CreateDraftAsync(
            DraftInput(type, racingPartyId, seed.KeptProductId, seed.RacingProductId),
            DraftCreatorUserId);

        Assert.True(race.HasFired);
        var error = Assert.Single(result.Errors);
        AssertPartyNotFound(type, error);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await AssertNoDraftWrittenAsync(seed);
    }

    [Fact]
    public async Task OrderCreate_WhenItemProductIsDeletedAfterPreCheck_ReturnsProductNotFoundOnItemField()
    {
        var seed = await SeedDraftCatalogAsync();
        var race = Race<Order>(EntityState.Added, () => DeleteProductAsync(seed.RacingProductId));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateOrderService(dbContext).CreateDraftAsync(
            DraftInput(OrderType.Sale, seed.CustomerId, seed.KeptProductId, seed.RacingProductId),
            DraftCreatorUserId);

        Assert.True(race.HasFired);
        var error = Assert.Single(result.Errors);
        AssertError(error, ServiceErrorCategory.NotFound, ProductServiceErrorCodes.ProductNotFound);
        Assert.Equal(ItemProductField(1), error.Field);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await AssertNoDraftWrittenAsync(seed, racingProductDeleted: true);
    }

    [Fact]
    public async Task OrderCreate_WhenReferenceViolationIsNotCausedByMissingRecord_RethrowsAndRollsBack()
    {
        var seed = await SeedDraftCatalogAsync();
        // Bütün başvurular var olduğu hâlde FK ihlali: rollback sonrası yeniden kontrol hata bulamaz, ihlal beklenmeyen
        // kalır. Domain var olmayan ürünle kalem kurmadığından FK değeri EF üzerinden doğrudan bozulur.
        var corruptItem = new ConcurrentWriteBeforeSaveInterceptor(
            context => context.ChangeTracker.Entries<Order>().Any(entry => entry.State == EntityState.Added),
            context =>
            {
                context.ChangeTracker.Entries<OrderItem>().First().Property(item => item.ProductId).CurrentValue =
                    int.MaxValue;
                return Task.CompletedTask;
            });
        await using var dbContext = CreateDbContext(corruptItem);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => CreateOrderService(dbContext).CreateDraftAsync(
            DraftInput(OrderType.Sale, seed.CustomerId, seed.KeptProductId, seed.RacingProductId),
            DraftCreatorUserId));

        Assert.True(corruptItem.HasFired);
        Assert.Equal(
            DatabaseConstraintNames.OrderItemProductForeignKey,
            SqlServerConstraintViolation.FindConstraintName(exception));
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await AssertNoDraftWrittenAsync(seed);
    }

    [Theory]
    [InlineData(OrderType.Sale)]
    [InlineData(OrderType.Purchase)]
    public async Task OrderUpdate_WhenNewPartyIsDeletedAfterPreCheck_ReturnsPartyNotFoundAndKeepsDraft(OrderType type)
    {
        var seed = await SeedDraftCatalogAsync();
        var draft = await SeedExistingDraftAsync(type, seed);
        var racingPartyId = type == OrderType.Sale
            ? await SeedCustomerAsync()
            : await SeedSupplierAsync();
        var race = Race<Order>(EntityState.Modified, () => DeletePartyAsync(type, racingPartyId));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateOrderService(dbContext).UpdateDraftAsync(
            draft.Id,
            DraftInput(type, racingPartyId, seed.KeptProductId) with
            {
                RowVersion = await RowVersions.OfOrderAsync(dbContext, draft.Id)
            });

        Assert.True(race.HasFired);
        var error = Assert.Single(result.Errors);
        AssertPartyNotFound(type, error);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await AssertDraftUnchangedAsync(draft, seed);
    }

    [Fact]
    public async Task OrderUpdate_WhenAddedItemProductIsDeletedAfterPreCheck_ReturnsProductNotFoundAndKeepsDraft()
    {
        var seed = await SeedDraftCatalogAsync();
        var draft = await SeedExistingDraftAsync(OrderType.Sale, seed);
        var race = Race<OrderItem>(EntityState.Added, () => DeleteProductAsync(seed.RacingProductId));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateOrderService(dbContext).UpdateDraftAsync(
            draft.Id,
            DraftInput(OrderType.Sale, seed.CustomerId, seed.KeptProductId, seed.RacingProductId) with
            {
                RowVersion = await RowVersions.OfOrderAsync(dbContext, draft.Id)
            });

        Assert.True(race.HasFired);
        var error = Assert.Single(result.Errors);
        AssertError(error, ServiceErrorCategory.NotFound, ProductServiceErrorCodes.ProductNotFound);
        Assert.Equal(ItemProductField(1), error.Field);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await AssertDraftUnchangedAsync(draft, seed, racingProductDeleted: true);
    }

    private async Task<DraftCatalog> SeedDraftCatalogAsync()
    {
        await using var dbContext = CreateDbContext();
        var category = NewCategory("Race Draft Category");
        // Kalan ürün açılış hareketi taşır; yarışta silinen ürünün geçmişi yoktur, böylece silme FK'ya takılmaz.
        var keptProduct = NewProduct(category, name: "Kept Product", sku: UniqueSku("KEPT"), price: 4.00m, stockQuantity: KeptProductStock);
        var racingProduct = NewProduct(category, name: "Racing Product", sku: UniqueSku("RACING"), price: 6.00m);
        var customer = NewCustomer("Race Draft Customer");
        var supplier = NewSupplier("Race Draft Supplier");
        dbContext.AddRange(keptProduct, racingProduct, customer, supplier, NewDraftCreator());
        await dbContext.SaveChangesAsync();
        return new DraftCatalog(keptProduct.Id, racingProduct.Id, customer.Id, supplier.Id);
    }

    private async Task<PersistedDraft> SeedExistingDraftAsync(OrderType type, DraftCatalog seed)
    {
        await using var dbContext = CreateDbContext();
        var party = type == OrderType.Sale
            ? OrderParty.Sale(await dbContext.Customers.SingleAsync(customer => customer.Id == seed.CustomerId))
            : OrderParty.Purchase(await dbContext.Suppliers.SingleAsync(supplier => supplier.Id == seed.SupplierId));
        var keptProduct = await dbContext.Products.SingleAsync(product => product.Id == seed.KeptProductId);
        var draft = NewDraft(party, DefaultDateUtc, (keptProduct, 1));
        dbContext.Orders.Add(draft);
        await dbContext.SaveChangesAsync();
        return new PersistedDraft(draft.Id, draft.CustomerId, draft.SupplierId, draft.TotalAmount, draft.RowVersion);
    }

    private async Task DeletePartyAsync(OrderType type, int partyId)
    {
        await using var dbContext = CreateDbContext();
        if (type == OrderType.Sale)
        {
            await dbContext.Customers.Where(customer => customer.Id == partyId).ExecuteDeleteAsync();
        }
        else
        {
            await dbContext.Suppliers.Where(supplier => supplier.Id == partyId).ExecuteDeleteAsync();
        }
    }

    private async Task DeleteProductAsync(int productId)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Products.Where(product => product.Id == productId).ExecuteDeleteAsync();
    }

    // Yeni bağlamla: sipariş, kalem, sayaç (DEC-016 numarası tüketilmez), stok ve defter yarıştan önceki gibidir.
    private async Task AssertNoDraftWrittenAsync(DraftCatalog seed, bool racingProductDeleted = false)
    {
        await using var verification = CreateDbContext();
        Assert.False(await verification.Orders.AnyAsync());
        Assert.False(await verification.OrderItems.AnyAsync());
        Assert.False(await verification.OrderNumberCounters.AnyAsync());
        await AssertCatalogUnchangedAsync(verification, seed, racingProductDeleted);
    }

    private async Task AssertDraftUnchangedAsync(
        PersistedDraft draft,
        DraftCatalog seed,
        bool racingProductDeleted = false)
    {
        await using var verification = CreateDbContext();
        var persisted = await verification.Orders
            .Include(order => order.Items)
            .SingleAsync(order => order.Id == draft.Id);
        Assert.Equal(OrderStatus.Draft, persisted.Status);
        Assert.Equal(draft.CustomerId, persisted.CustomerId);
        Assert.Equal(draft.SupplierId, persisted.SupplierId);
        Assert.Equal(draft.TotalAmount, persisted.TotalAmount);
        Assert.Equal(draft.RowVersion, persisted.RowVersion);
        var item = Assert.Single(persisted.Items);
        Assert.Equal((seed.KeptProductId, 1), (item.ProductId, item.Quantity));
        await AssertCatalogUnchangedAsync(verification, seed, racingProductDeleted);
    }

    private static async Task AssertCatalogUnchangedAsync(
        ApplicationDbContext verification,
        DraftCatalog seed,
        bool racingProductDeleted)
    {
        var stocks = await verification.Products
            .OrderBy(product => product.Id)
            .Select(product => new { product.Id, product.StockQuantity })
            .ToListAsync();
        Assert.Equal(KeptProductStock, stocks.Single(product => product.Id == seed.KeptProductId).StockQuantity);
        Assert.Equal(racingProductDeleted ? 0 : 1, stocks.Count(product => product.Id == seed.RacingProductId));
        Assert.Equal(1, await verification.StockMovements.CountAsync());
        Assert.False(await verification.StockMovements.AnyAsync(movement => movement.OrderId != null));
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verification);
    }

    private static void AssertPartyNotFound(OrderType type, ServiceError error)
    {
        if (type == OrderType.Sale)
        {
            AssertError(error, ServiceErrorCategory.NotFound, CustomerServiceErrorCodes.CustomerNotFound);
            Assert.Equal(nameof(OrderDraftRequest.CustomerId), error.Field);
        }
        else
        {
            AssertError(error, ServiceErrorCategory.NotFound, SupplierServiceErrorCodes.SupplierNotFound);
            Assert.Equal(nameof(OrderDraftRequest.SupplierId), error.Field);
        }
    }

    private static OrderDraftRequest DraftInput(OrderType type, int partyId, params int[] productIds)
    {
        return new OrderDraftRequest
        {
            Type = type,
            CustomerId = type == OrderType.Sale ? partyId : null,
            SupplierId = type == OrderType.Purchase ? partyId : null,
            Items = productIds.Select(productId => new OrderItemRequest { ProductId = productId, Quantity = 2 }).ToList()
        };
    }

    private static string ItemProductField(int index)
    {
        return $"{nameof(OrderDraftRequest.Items)}[{index}].{nameof(OrderItemRequest.ProductId)}";
    }

    private static OrderService CreateOrderService(ApplicationDbContext dbContext)
    {
        return TestServices.CreateOrderService(dbContext, NullLogger<OrderService>.Instance, TimeProvider.System);
    }

    private static ApplicationUser NewDraftCreator()
    {
        return new ApplicationUser
        {
            Id = DraftCreatorUserId,
            UserName = "constraint-race-user",
            NormalizedUserName = "CONSTRAINT-RACE-USER",
            Email = "constraint-race@stockflow.test",
            NormalizedEmail = "CONSTRAINT-RACE@STOCKFLOW.TEST",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N")
        };
    }

    private sealed record DraftCatalog(int KeptProductId, int RacingProductId, int CustomerId, int SupplierId);

    private sealed record PersistedDraft(
        int Id,
        int? CustomerId,
        int? SupplierId,
        decimal TotalAmount,
        byte[] RowVersion);
}
