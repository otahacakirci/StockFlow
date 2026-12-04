using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.Application.Categories;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Services;

public sealed class ProductServiceTests : SqlServerDatabaseTestBase
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 2, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetListAsync_AppliesSearchFiltersSortPaginationAndProjectionWithoutTracking()
    {
        var categories = await SeedCategoriesAsync();
        await SeedProductAsync(categories.FirstId, "Paper", "OFF-PAPER", 5.00m, 2, 5);
        await SeedProductAsync(categories.FirstId, "Pen", "OFF-PEN", 10.00m, 0, 2);
        await SeedProductAsync(categories.SecondId, "Shelf", "WH-SHELF", 100.00m, 1, 1);

        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        var result = await service.GetListAsync(new ProductListRequest
        {
            SearchTerm = "  off  ",
            CategoryId = categories.FirstId,
            LowStockOnly = true,
            SortOrder = ProductSortOrder.PriceDescending,
            Page = 1,
            PageSize = 1
        });

        Assert.Equal("off", result.SearchTerm);
        Assert.Equal(categories.FirstId, result.CategoryId);
        Assert.True(result.LowStockOnly);
        Assert.Equal(ProductSortOrder.PriceDescending, result.SortOrder);
        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
        var item = Assert.Single(result.Items);
        Assert.Equal("Pen", item.Name);
        Assert.Equal("Primary", item.CategoryName);
        Assert.True(item.IsLowStock);
        Assert.True(item.CanDelete);

        var nameSearch = await service.GetListAsync(new ProductListRequest
        {
            SearchTerm = "shelf"
        });
        Assert.Equal("Shelf", Assert.Single(nameSearch.Items).Name);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetListAsync_NormalizesInvalidValuesAndHandlesEmptyResults()
    {
        var categories = await SeedCategoriesAsync();
        await SeedProductAsync(categories.FirstId, "Beta", "BETA", 2.00m, 1, 0);
        await SeedProductAsync(categories.FirstId, "Alpha", "ALPHA", 1.00m, 1, 0);

        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        var normalized = await service.GetListAsync(new ProductListRequest
        {
            SearchTerm = "   ",
            CategoryId = 0,
            SortOrder = (ProductSortOrder)int.MaxValue,
            Page = int.MaxValue,
            PageSize = int.MaxValue
        });

        Assert.Null(normalized.SearchTerm);
        Assert.Null(normalized.CategoryId);
        Assert.Equal(ProductSortOrder.NameAscending, normalized.SortOrder);
        Assert.Equal(1, normalized.Page);
        Assert.Equal(100, normalized.PageSize);
        Assert.Equal(["Alpha", "Beta"], normalized.Items.Select(item => item.Name));

        var empty = await service.GetListAsync(new ProductListRequest
        {
            SearchTerm = "missing",
            Page = -1,
            PageSize = 0
        });
        Assert.Equal(1, empty.Page);
        Assert.Equal(20, empty.PageSize);
        Assert.Equal(0, empty.TotalPages);
        Assert.Empty(empty.Items);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsCategoryProjectionAndNotFoundError()
    {
        var categories = await SeedCategoriesAsync();
        var productId = await SeedProductAsync(
            categories.FirstId,
            "Detail Product",
            "DETAIL",
            3.50m,
            0,
            2);

        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        var product = AssertSuccess(await service.GetByIdAsync(productId));
        Assert.Equal("Primary", product.CategoryName);
        Assert.True(product.IsLowStock);
        Assert.True(product.CanDelete);
        Assert.Empty(dbContext.ChangeTracker.Entries());

        AssertFailure(
            await service.GetByIdAsync(int.MaxValue),
            ServiceErrorCategory.NotFound,
            ProductServiceErrorCodes.ProductNotFound);
    }

    [Fact]
    public async Task CreateAsync_WithPositiveInitialStock_CreatesProductAndOpeningBalanceMovementAtomically()
    {
        var categories = await SeedCategoriesAsync();

        await using var dbContext = CreateDbContext();
        var created = AssertSuccess(await CreateService(dbContext).CreateAsync(new CreateProductRequest
        {
            Name = "  Opening Product  ",
            Sku = "  Open-001  ",
            Price = 19.34m,
            StockQuantity = 5,
            MinimumStockQuantity = 5,
            CategoryId = categories.FirstId
        }));

        Assert.Equal("Opening Product", created.Name);
        Assert.Equal("Open-001", created.Sku);
        Assert.Equal(19.34m, created.Price);
        Assert.Equal(5, created.StockQuantity);
        Assert.Equal("Primary", created.CategoryName);
        Assert.True(created.IsLowStock);
        Assert.False(created.CanDelete);

        await using var verificationContext = CreateDbContext();
        Assert.Equal(19.34m, await verificationContext.Products
            .Where(product => product.Id == created.Id)
            .Select(product => product.Price)
            .SingleAsync());
        Assert.Equal(5, await verificationContext.Products
            .Where(product => product.Id == created.Id)
            .Select(product => product.StockQuantity)
            .SingleAsync());

        var movement = Assert.Single(await verificationContext.StockMovements.AsNoTracking().ToListAsync());
        Assert.Equal(created.Id, movement.ProductId);
        Assert.Null(movement.OrderId);
        Assert.Equal(StockMovementType.OpeningBalance, movement.Type);
        Assert.Equal(5, movement.Quantity);
        Assert.Equal(FixedUtcNow.UtcDateTime, movement.MovementDate);
        Assert.False(string.IsNullOrWhiteSpace(movement.Description));
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);

        var fetched = AssertSuccess(await CreateService(verificationContext).GetByIdAsync(created.Id));
        Assert.False(fetched.CanDelete);
    }

    [Fact]
    public async Task CreateAsync_WithZeroInitialStock_CreatesNoMovementAndKeepsProductDeletable()
    {
        var categories = await SeedCategoriesAsync();

        await using var dbContext = CreateDbContext();
        var created = AssertSuccess(await CreateService(dbContext).CreateAsync(
            ValidCreate(categories.FirstId, sku: "ZERO-OPEN", stockQuantity: 0)));

        Assert.Equal(0, created.StockQuantity);
        Assert.True(created.CanDelete);

        await using (var verificationContext = CreateDbContext())
        {
            Assert.False(await verificationContext.StockMovements.AnyAsync());
            await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);
        }

        await using var deleteContext = CreateDbContext();
        Assert.True((await CreateService(deleteContext).DeleteAsync(created.Id)).IsSuccess);
    }

    [Fact]
    public async Task CreateAsync_WhenOpeningBalanceInsertFails_RollsBackProductAndMovement()
    {
        var categories = await SeedCategoriesAsync();

        await using (var failingContext = CreateDbContext(new FailStockMovementInsertInterceptor()))
        {
            // EF Core komut hatasını DbUpdateException ile sarabilir; kök neden interceptor'ın hatası olmalıdır.
            var exception = await Assert.ThrowsAnyAsync<Exception>(() => CreateService(failingContext).CreateAsync(
                ValidCreate(categories.FirstId, sku: "OPENING-FAILURE", stockQuantity: 7)));
            Assert.True(
                exception is TestPersistenceException || exception.InnerException is TestPersistenceException,
                $"Beklenmeyen hata: {exception.GetType().Name}");
            Assert.Empty(failingContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        Assert.False(await verificationContext.Products.AnyAsync(product => product.Sku == "OPENING-FAILURE"));
        Assert.False(await verificationContext.StockMovements.AnyAsync());
    }

    [Fact]
    public async Task DeleteAsync_WhenProductHasOpeningBalance_ReturnsBusinessRuleAndPreservesLedger()
    {
        var categories = await SeedCategoriesAsync();
        int productId;
        await using (var createContext = CreateDbContext())
        {
            productId = AssertSuccess(await CreateService(createContext).CreateAsync(
                ValidCreate(categories.FirstId, sku: "OPENED", stockQuantity: 3))).Id;
        }

        await using (var deleteContext = CreateDbContext())
        {
            AssertFailure(
                await CreateService(deleteContext).DeleteAsync(productId),
                ServiceErrorCategory.BusinessRule,
                ProductServiceErrorCodes.ProductHasHistory);
        }

        await using var verificationContext = CreateDbContext();
        Assert.True(await verificationContext.Products.AnyAsync(product => product.Id == productId));
        Assert.Equal(1, await verificationContext.StockMovements.CountAsync(movement => movement.ProductId == productId));
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationErrorsForInvalidInput()
    {
        var categories = await SeedCategoriesAsync();

        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        AssertFailure(await service.CreateAsync(null), ServiceErrorCategory.Validation, ProductServiceErrorCodes.InputRequired);
        AssertFailure(await service.CreateAsync(ValidCreate(categories.FirstId, name: " ")), ServiceErrorCategory.Validation, ProductServiceErrorCodes.NameRequired);
        AssertFailure(await service.CreateAsync(ValidCreate(categories.FirstId, name: new string('n', 151))), ServiceErrorCategory.Validation, ProductServiceErrorCodes.NameTooLong);
        AssertFailure(await service.CreateAsync(ValidCreate(categories.FirstId, sku: " ")), ServiceErrorCategory.Validation, ProductServiceErrorCodes.SkuRequired);
        AssertFailure(await service.CreateAsync(ValidCreate(categories.FirstId, sku: new string('s', 65))), ServiceErrorCategory.Validation, ProductServiceErrorCodes.SkuTooLong);
        AssertFailure(await service.CreateAsync(ValidCreate(categories.FirstId, price: 0)), ServiceErrorCategory.Validation, ProductServiceErrorCodes.PriceInvalid);
        AssertFailure(await service.CreateAsync(ValidCreate(categories.FirstId, price: 1.234m)), ServiceErrorCategory.Validation, ProductServiceErrorCodes.PriceInvalid);
        AssertFailure(await service.CreateAsync(ValidCreate(categories.FirstId, stockQuantity: -1)), ServiceErrorCategory.Validation, ProductServiceErrorCodes.StockQuantityInvalid);
        AssertFailure(await service.CreateAsync(ValidCreate(categories.FirstId, minimumStockQuantity: -1)), ServiceErrorCategory.Validation, ProductServiceErrorCodes.MinimumStockQuantityInvalid);
        AssertFailure(await service.CreateAsync(ValidCreate(categoryId: 0)), ServiceErrorCategory.Validation, ProductServiceErrorCodes.CategoryInvalid);

        Assert.False(await dbContext.Products.AnyAsync());
    }

    [Fact]
    public async Task CreateAsync_SeparatesMissingCategoryAndDuplicateSkuAndDatabaseConstraintProtectsSku()
    {
        var categories = await SeedCategoriesAsync();

        await using (var serviceContext = CreateDbContext())
        {
            var service = CreateService(serviceContext);
            AssertFailure(
                await service.CreateAsync(ValidCreate(int.MaxValue)),
                ServiceErrorCategory.NotFound,
                CategoryServiceErrorCodes.CategoryNotFound);

            AssertSuccess(await service.CreateAsync(ValidCreate(categories.FirstId, sku: "SKU-ONE")));
            AssertFailure(
                await service.CreateAsync(ValidCreate(categories.FirstId, sku: "sku-one")),
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.SkuDuplicate);
        }

        await using var constraintContext = CreateDbContext();
        constraintContext.Products.Add(NewProduct(
            categories.FirstId,
            name: "Constraint Duplicate",
            sku: "SKU-ONE",
            price: 1.00m));
        await Assert.ThrowsAsync<DbUpdateException>(() => constraintContext.SaveChangesAsync());
    }

    [Fact]
    public async Task UpdateAsync_ChangesEditableFieldsAndPreservesStockAndOrderPriceSnapshot()
    {
        var categories = await SeedCategoriesAsync();
        var productId = await SeedProductAsync(
            categories.FirstId,
            "Original",
            "ORIGINAL",
            5.00m,
            7,
            1);
        var orderId = await SeedDraftOrderAsync(productId, expectedUnitPrice: 5.00m);

        await using (var updateContext = CreateDbContext())
        {
            var service = CreateService(updateContext);
            var result = await service.UpdateAsync(
                productId,
                new UpdateProductRequest
                {
                    Name = "  Updated  ",
                    Sku = "  UPDATED  ",
                    Price = 19.34m,
                    MinimumStockQuantity = 8,
                    CategoryId = categories.SecondId,
                    RowVersion = await ProductVersionAsync(productId)
                });

            Assert.True(result.IsSuccess);
            var updated = AssertSuccess(await service.GetByIdAsync(productId));
            Assert.Equal(7, updated.StockQuantity);
            Assert.Equal(19.34m, updated.Price);
            Assert.Equal("Secondary", updated.CategoryName);
            Assert.True(updated.IsLowStock);
            Assert.False(updated.CanDelete);
        }

        await using var verificationContext = CreateDbContext();
        var product = await verificationContext.Products.SingleAsync(candidate => candidate.Id == productId);
        Assert.Equal("Updated", product.Name);
        Assert.Equal("UPDATED", product.Sku);
        Assert.Equal(19.34m, product.Price);
        Assert.Equal(7, product.StockQuantity);
        Assert.Equal(8, product.MinimumStockQuantity);
        Assert.Equal(categories.SecondId, product.CategoryId);
        Assert.Equal(5.00m, await verificationContext.OrderItems
            .Where(item => item.OrderId == orderId && item.ProductId == productId)
            .Select(item => item.UnitPrice)
            .SingleAsync());
        var movement = Assert.Single(await verificationContext.StockMovements.AsNoTracking().ToListAsync());
        Assert.Equal(StockMovementType.OpeningBalance, movement.Type);
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(verificationContext);
    }

    [Fact]
    public async Task UpdateAsync_DoesNotQueryProductHistory()
    {
        var categories = await SeedCategoriesAsync();
        var productId = await SeedProductAsync(categories.FirstId, "Original", "ORIGINAL", 5.00m, 7, 1);
        var commands = new CommandTextRecorder();

        await using (var updateContext = CreateDbContext(commands))
        {
            var input = ValidUpdate(categories.SecondId) with { RowVersion = await ProductVersionAsync(productId) };
            Assert.True((await CreateService(updateContext).UpdateAsync(productId, input)).IsSuccess);
        }

        Assert.Contains(commands.Texts, text => text.Contains("[Products]", StringComparison.Ordinal));
        Assert.DoesNotContain(
            commands.Texts,
            text => text.Contains("[OrderItems]", StringComparison.Ordinal)
                || text.Contains("[StockMovements]", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UpdateAsync_SeparatesMissingProductCategoryAndDuplicateSku()
    {
        var categories = await SeedCategoriesAsync();
        var firstProductId = await SeedProductAsync(categories.FirstId, "First", "FIRST", 1.00m, 0, 0);
        await SeedProductAsync(categories.FirstId, "Second", "SECOND", 1.00m, 0, 0);

        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        AssertFailure(
            await service.UpdateAsync(int.MaxValue, ValidUpdate(categories.FirstId)),
            ServiceErrorCategory.NotFound,
            ProductServiceErrorCodes.ProductNotFound);
        AssertFailure(
            await service.UpdateAsync(firstProductId, null),
            ServiceErrorCategory.Validation,
            ProductServiceErrorCodes.InputRequired);
        var version = await ProductVersionAsync(firstProductId);
        var missingCategory = await service.UpdateAsync(
            firstProductId,
            ValidUpdate(int.MaxValue) with { RowVersion = version });
        AssertFailure(missingCategory, ServiceErrorCategory.NotFound, CategoryServiceErrorCodes.CategoryNotFound);
        Assert.Equal(nameof(UpdateProductRequest.CategoryId), missingCategory.Error!.Field);
        AssertFailure(
            await service.UpdateAsync(
                firstProductId,
                ValidUpdate(categories.FirstId, sku: "second") with { RowVersion = version }),
            ServiceErrorCategory.Validation,
            ProductServiceErrorCodes.SkuDuplicate);
    }

    [Fact]
    public async Task DeleteAsync_DeletesHistorylessProductEvenWhenStockIsNonzeroAndReturnsNotFoundAfterward()
    {
        var categories = await SeedCategoriesAsync();
        var productId = await SeedProductAsync(categories.FirstId, "Disposable", "DISPOSABLE", 1.00m, 0, 0);
        await using (var stockContext = CreateDbContext())
        {
            // Defter dışı stok yalnız bu kuralı yalıtmak için Domain'i atlayarak yazılır: silme kararı stoğa değil
            // geçmişe bakar.
            await stockContext.Products
                .Where(product => product.Id == productId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(product => product.StockQuantity, 9));
        }

        await using (var deleteContext = CreateDbContext())
        {
            var service = CreateService(deleteContext);
            var deleted = await service.DeleteAsync(productId);
            Assert.True(deleted.IsSuccess);
            Assert.Null(deleted.Error);

            AssertFailure(
                await service.DeleteAsync(productId),
                ServiceErrorCategory.NotFound,
                ProductServiceErrorCodes.ProductNotFound);
        }

        await using var verificationContext = CreateDbContext();
        Assert.False(await verificationContext.Products.AnyAsync(product => product.Id == productId));
    }

    [Fact]
    public async Task DeleteAsync_WhenOrderItemExists_ReturnsBusinessRuleAndPreservesProduct()
    {
        var categories = await SeedCategoriesAsync();
        var productId = await SeedProductAsync(categories.FirstId, "Ordered", "ORDERED", 2.00m, 0, 1);
        await SeedDraftOrderAsync(productId, expectedUnitPrice: 2.00m);

        await using (var deleteContext = CreateDbContext())
        {
            AssertFailure(
                await CreateService(deleteContext).DeleteAsync(productId),
                ServiceErrorCategory.BusinessRule,
                ProductServiceErrorCodes.ProductHasHistory);
        }

        await using var verificationContext = CreateDbContext();
        Assert.True(await verificationContext.Products.AnyAsync(product => product.Id == productId));
    }

    [Fact]
    public async Task DeleteAsync_WhenOnlyStockMovementExists_ReturnsBusinessRuleAndPreservesProduct()
    {
        var categories = await SeedCategoriesAsync();
        // Başlangıç stoğu siparişsiz OpeningBalance hareketi yazar; ürünün tek geçmişi bu harekettir.
        var productId = await SeedProductAsync(categories.FirstId, "Moved", "MOVED", 2.00m, 4, 1);

        await using (var deleteContext = CreateDbContext())
        {
            AssertFailure(
                await CreateService(deleteContext).DeleteAsync(productId),
                ServiceErrorCategory.BusinessRule,
                ProductServiceErrorCodes.ProductHasHistory);
        }

        await using var verificationContext = CreateDbContext();
        Assert.True(await verificationContext.Products.AnyAsync(product => product.Id == productId));
        Assert.False(await verificationContext.OrderItems.AnyAsync(item => item.ProductId == productId));
        Assert.True(await verificationContext.StockMovements.AnyAsync(movement => movement.ProductId == productId));
    }

    [Fact]
    public async Task CreateAsync_WhenPersistenceFails_RethrowsAndClearsTracker()
    {
        var categories = await SeedCategoriesAsync();

        await using (var failingContext = CreateDbContext(new ThrowBeforeSaveChangesInterceptor()))
        {
            var service = CreateService(failingContext);
            await Assert.ThrowsAsync<TestPersistenceException>(() => service.CreateAsync(
                ValidCreate(categories.FirstId, sku: "PERSISTENCE-FAILURE", stockQuantity: 4)));
            Assert.Empty(failingContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        Assert.False(await verificationContext.Products.AnyAsync(
            product => product.Sku == "PERSISTENCE-FAILURE"));
        Assert.False(await verificationContext.StockMovements.AnyAsync());
    }

    [Fact]
    public async Task UpdateAsync_WhenProductChangedAfterFormWasOpened_ReturnsConflictUntilCurrentVersionIsSent()
    {
        // DEC-019 / BR-CONC-07, AC-24: iki kullanıcı formu aynı sürümle açar; ilk kayıt kazanır, ikinci kayıt ilkini ezmez.
        var categories = await SeedCategoriesAsync();
        var productId = await SeedProductAsync(categories.FirstId, "Original", "ORIGINAL", 5.00m, 7, 1);
        var openedVersion = await ProductVersionAsync(productId);

        await using (var firstUserContext = CreateDbContext())
        {
            Assert.True((await CreateService(firstUserContext).UpdateAsync(
                productId,
                ValidUpdate(categories.FirstId, sku: "FIRST-USER") with { RowVersion = openedVersion })).IsSuccess);
        }

        var before = await ReadProductStateAsync(productId);
        Assert.NotEqual(openedVersion, before.RowVersion);

        foreach (var staleToken in new[] { openedVersion, null, string.Empty, "not-a-row-version" })
        {
            await using var secondUserContext = CreateDbContext();
            AssertFailure(
                await CreateService(secondUserContext).UpdateAsync(
                    productId,
                    ValidUpdate(categories.SecondId, sku: "SECOND-USER") with { RowVersion = staleToken }),
                ServiceErrorCategory.Conflict,
                ProductServiceErrorCodes.ConcurrencyConflict);
            Assert.Empty(secondUserContext.ChangeTracker.Entries());
        }

        Assert.Equal(before, await ReadProductStateAsync(productId));

        // Güncel değerleri gören kullanıcı yeni token'la bilinçli olarak üzerine yazar.
        await using (var overwriteContext = CreateDbContext())
        {
            Assert.True((await CreateService(overwriteContext).UpdateAsync(
                productId,
                ValidUpdate(categories.SecondId, sku: "SECOND-USER") with { RowVersion = before.RowVersion })).IsSuccess);
        }

        var after = await ReadProductStateAsync(productId);
        Assert.Equal("SECOND-USER", after.Sku);
        Assert.Equal(categories.SecondId, after.CategoryId);
        Assert.Equal(7, after.StockQuantity);
        Assert.Equal(before.MovementCount, after.MovementCount);
    }

    [Fact]
    public async Task UpdateAsync_WhenProductChangesConcurrentlyBeforeSave_ReturnsConflictAndKeepsConcurrentWrite()
    {
        var categories = await SeedCategoriesAsync();
        var productId = await SeedProductAsync(categories.FirstId, "Original", "ORIGINAL", 1.00m, 10, 0);

        // Form güncel sürümle açılmıştır; sürüm okuma ile kayıt arasında değişir ve kayıttaki RowVersion denetimi yakalar.
        var input = ValidUpdate(categories.SecondId) with { RowVersion = await ProductVersionAsync(productId) };
        await using (var updateContext = CreateDbContext(new ConcurrentWriteBeforeSaveInterceptor(
            () => SetStockQuantityConcurrentlyAsync(productId, 3))))
        {
            AssertFailure(
                await CreateService(updateContext).UpdateAsync(productId, input),
                ServiceErrorCategory.Conflict,
                ProductServiceErrorCodes.ConcurrencyConflict);
            Assert.Empty(updateContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        var product = await verificationContext.Products
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == productId);
        Assert.Equal("Original", product.Name);
        Assert.Equal("ORIGINAL", product.Sku);
        Assert.Equal(categories.FirstId, product.CategoryId);
        Assert.Equal(3, product.StockQuantity);
    }

    [Fact]
    public async Task DeleteAsync_WhenProductChangesConcurrentlyBeforeSave_ReturnsConflictAndPreservesProduct()
    {
        var categories = await SeedCategoriesAsync();
        // Stoksuz ürün geçmişsizdir; silme ön kontrolü geçer ve yarış RowVersion çakışmasıyla yakalanır.
        var productId = await SeedProductAsync(categories.FirstId, "Racing", "RACING", 1.00m, 0, 0);

        await using (var deleteContext = CreateDbContext(new ConcurrentWriteBeforeSaveInterceptor(
            () => SetStockQuantityConcurrentlyAsync(productId, 4))))
        {
            AssertFailure(
                await CreateService(deleteContext).DeleteAsync(productId),
                ServiceErrorCategory.Conflict,
                ProductServiceErrorCodes.ConcurrencyConflict);
            Assert.Empty(deleteContext.ChangeTracker.Entries());
        }

        await using var verificationContext = CreateDbContext();
        Assert.Equal(
            4,
            await verificationContext.Products
                .Where(product => product.Id == productId)
                .Select(product => product.StockQuantity)
                .SingleAsync());
    }

    private async Task SetStockQuantityConcurrentlyAsync(int productId, int stockQuantity)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Products
            .Where(product => product.Id == productId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(
                product => product.StockQuantity,
                stockQuantity));
    }

    private async Task<CategorySeed> SeedCategoriesAsync()
    {
        await using var dbContext = CreateDbContext();
        var first = NewCategory("Primary");
        var second = NewCategory("Secondary");
        dbContext.Categories.AddRange(first, second);
        await dbContext.SaveChangesAsync();
        return new CategorySeed(first.Id, second.Id);
    }

    private async Task<int> SeedProductAsync(
        int categoryId,
        string name,
        string sku,
        decimal price,
        int stockQuantity,
        int minimumStockQuantity)
    {
        await using var dbContext = CreateDbContext();
        var product = NewProduct(
            categoryId,
            name: name,
            sku: sku,
            price: price,
            stockQuantity: stockQuantity,
            minimumStockQuantity: minimumStockQuantity);
        dbContext.Products.Add(product);
        await dbContext.SaveChangesAsync();
        return product.Id;
    }

    private async Task<int> SeedDraftOrderAsync(int productId, decimal expectedUnitPrice)
    {
        await using var dbContext = CreateDbContext();
        var product = await dbContext.Products.SingleAsync(candidate => candidate.Id == productId);
        var order = NewSaleDraft(NewCustomer("Product Test Customer"), (product, 1));
        Assert.Equal(expectedUnitPrice, order.Items.Single().UnitPrice);
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();
        return order.Id;
    }

    private static CreateProductRequest ValidCreate(
        int categoryId,
        string name = "Valid Product",
        string sku = "VALID-SKU",
        decimal price = 1.00m,
        int stockQuantity = 0,
        int minimumStockQuantity = 0)
    {
        return new CreateProductRequest
        {
            Name = name,
            Sku = sku,
            Price = price,
            StockQuantity = stockQuantity,
            MinimumStockQuantity = minimumStockQuantity,
            CategoryId = categoryId
        };
    }

    // DEC-019: düzenleme isteği, formun açıldığı andaki gibi ürünün güncel satır sürümünü taşır.
    private async Task<string> ProductVersionAsync(int productId)
    {
        await using var dbContext = CreateDbContext();
        return await RowVersions.OfProductAsync(dbContext, productId);
    }

    // Ürün alanlarının, stoğun, hareket sayısının ve satır sürümünün kalıcı durumu; yeni bir bağlamla okunur.
    private async Task<PersistedProductState> ReadProductStateAsync(int productId)
    {
        await using var dbContext = CreateDbContext();
        var product = await dbContext.Products.AsNoTracking().SingleAsync(candidate => candidate.Id == productId);
        var movementCount = await dbContext.StockMovements.CountAsync(movement => movement.ProductId == productId);
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(dbContext);
        return new PersistedProductState(
            product.Name,
            product.Sku,
            product.Price,
            product.MinimumStockQuantity,
            product.CategoryId,
            product.StockQuantity,
            movementCount,
            RowVersionToken.Format(product.RowVersion));
    }

    private sealed record PersistedProductState(
        string Name,
        string Sku,
        decimal Price,
        int MinimumStockQuantity,
        int CategoryId,
        int StockQuantity,
        int MovementCount,
        string RowVersion);

    private static UpdateProductRequest ValidUpdate(int categoryId, string sku = "UPDATED-SKU")
    {
        return new UpdateProductRequest
        {
            Name = "Updated Product",
            Sku = sku,
            Price = 2.00m,
            MinimumStockQuantity = 1,
            CategoryId = categoryId
        };
    }

    private static ProductService CreateService(ApplicationDbContext dbContext)
    {
        return TestServices.CreateProductService(dbContext, new TestTimeProvider(FixedUtcNow), NullLogger<ProductService>.Instance);
    }

    private static T AssertSuccess<T>(ServiceResult<T> result)
    {
        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        return Assert.IsType<T>(result.Value);
    }

    private static void AssertFailure<T>(
        ServiceResult<T> result,
        ServiceErrorCategory category,
        string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.NotNull(result.Error);
        Assert.Equal(category, result.Error.Category);
        Assert.Equal(code, result.Error.Code);
    }

    private static void AssertFailure(
        ServiceResult result,
        ServiceErrorCategory category,
        string code)
    {
        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(category, result.Error.Category);
        Assert.Equal(code, result.Error.Code);
    }

    private sealed record CategorySeed(int FirstId, int SecondId);

    private sealed class CommandTextRecorder : DbCommandInterceptor
    {
        public List<string> Texts { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Texts.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class ThrowBeforeSaveChangesInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            throw new TestPersistenceException();
        }
    }

    // Service okuması ile kaydı arasında başka bir bağlamın aynı satırı değiştirmesini (ör. eşzamanlı onayın stok yazımı) simüle eder.
    private sealed class ConcurrentWriteBeforeSaveInterceptor(Func<Task> concurrentWrite)
        : SaveChangesInterceptor
    {
        private bool hasWritten;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!hasWritten)
            {
                hasWritten = true;
                await concurrentWrite();
            }

            return result;
        }
    }

    // Ürün satırı yazıldıktan sonra açılış hareketinin INSERT komutunu düşürür; tek SaveChangesAsync transaction'ının
    // ürünü de geri aldığını kanıtlar.
    private sealed class FailStockMovementInsertInterceptor : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            ThrowIfStockMovementInsert(command);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            ThrowIfStockMovementInsert(command);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        private static void ThrowIfStockMovementInsert(DbCommand command)
        {
            if (command.CommandText.Contains("INSERT INTO [StockMovements]", StringComparison.Ordinal))
            {
                throw new TestPersistenceException();
            }
        }
    }

    private sealed class TestPersistenceException : Exception;
}
