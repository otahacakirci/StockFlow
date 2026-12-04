using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.Application.Categories;
using StockFlow.Application.Common;
using StockFlow.Application.Customers;
using StockFlow.Application.Products;
using StockFlow.Application.Suppliers;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Services;

/// <summary>
/// Ön kontrol geçtikten sonra, kayıttan hemen önce başka bir bağlamın çakışan satırı yazdığı yarışlar (AC-13).
/// </summary>
public sealed partial class ConstraintViolationRaceTests : SqlServerDatabaseTestBase
{
    private const string RacingSku = "RACE-SKU";

    [Fact]
    public async Task ProductCreate_WhenSameSkuIsInsertedAfterPreCheck_ReturnsSkuValidationError()
    {
        var categoryId = await SeedCategoryAsync();
        var race = Race<Product>(
            EntityState.Added,
            async () => await SeedProductAsync(categoryId, RacingSku));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateProductService(dbContext)
            .CreateAsync(ValidCreate(categoryId, RacingSku));

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.Validation, ProductServiceErrorCodes.SkuDuplicate);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await using var verification = CreateDbContext();
        Assert.Equal(1, await verification.Products.CountAsync(product => product.Sku == RacingSku));
        Assert.False(await verification.StockMovements.AnyAsync());
    }

    [Fact]
    public async Task ProductUpdate_WhenSameSkuIsInsertedAfterPreCheck_ReturnsSkuValidationError()
    {
        var categoryId = await SeedCategoryAsync();
        var productId = await SeedProductAsync(categoryId, "ORIGINAL-SKU");
        var race = Race<Product>(
            EntityState.Modified,
            async () => await SeedProductAsync(categoryId, RacingSku));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateProductService(dbContext)
            .UpdateAsync(productId, ValidUpdate(categoryId, RacingSku) with
            {
                RowVersion = await RowVersions.OfProductAsync(dbContext, productId)
            });

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.Validation, ProductServiceErrorCodes.SkuDuplicate);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await using var verification = CreateDbContext();
        var persisted = await verification.Products.SingleAsync(product => product.Id == productId);
        Assert.Equal("ORIGINAL-SKU", persisted.Sku);
    }

    [Fact]
    public async Task ProductCreate_WhenCategoryIsDeletedAfterPreCheck_ReturnsCategoryNotFound()
    {
        var categoryId = await SeedCategoryAsync();
        var race = Race<Product>(EntityState.Added, () => DeleteCategoryAsync(categoryId));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateProductService(dbContext)
            .CreateAsync(ValidCreate(categoryId, RacingSku));

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.NotFound, CategoryServiceErrorCodes.CategoryNotFound);
        Assert.Equal(nameof(CreateProductRequest.CategoryId), result.Error!.Field);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await using var verification = CreateDbContext();
        Assert.Equal(0, await verification.Products.CountAsync());
        Assert.False(await verification.StockMovements.AnyAsync());
    }

    [Fact]
    public async Task ProductUpdate_WhenCategoryIsDeletedAfterPreCheck_ReturnsCategoryNotFound()
    {
        var originalCategoryId = await SeedCategoryAsync();
        var targetCategoryId = await SeedCategoryAsync();
        var productId = await SeedProductAsync(originalCategoryId, "ORIGINAL-SKU");
        var race = Race<Product>(EntityState.Modified, () => DeleteCategoryAsync(targetCategoryId));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateProductService(dbContext)
            .UpdateAsync(productId, ValidUpdate(targetCategoryId, "ORIGINAL-SKU") with
            {
                RowVersion = await RowVersions.OfProductAsync(dbContext, productId)
            });

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.NotFound, CategoryServiceErrorCodes.CategoryNotFound);
        Assert.Equal(nameof(CreateProductRequest.CategoryId), result.Error!.Field);
        await using var verification = CreateDbContext();
        var persisted = await verification.Products.SingleAsync(product => product.Id == productId);
        Assert.Equal(originalCategoryId, persisted.CategoryId);
    }

    [Fact]
    public async Task ProductDelete_WhenOrderItemIsAddedAfterPreCheck_ReturnsHistoryBusinessRule()
    {
        var productId = await SeedProductAsync(await SeedCategoryAsync(), RacingSku);
        var race = Race<Product>(EntityState.Deleted, () => SeedOrderAsync(orderItemProductId: productId));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateProductService(dbContext).DeleteAsync(productId);

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.BusinessRule, ProductServiceErrorCodes.ProductHasHistory);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await using var verification = CreateDbContext();
        Assert.True(await verification.Products.AnyAsync(product => product.Id == productId));
        Assert.Equal(1, await verification.OrderItems.CountAsync());
    }

    [Fact]
    public async Task ProductDelete_WhenStockMovementIsAddedAfterPreCheck_ReturnsHistoryBusinessRule()
    {
        var productId = await SeedProductAsync(await SeedCategoryAsync(), RacingSku);
        var race = Race<Product>(EntityState.Deleted, () => SeedMovementAsync(productId));
        await using var dbContext = CreateDbContext(race);

        var result = await CreateProductService(dbContext).DeleteAsync(productId);

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.BusinessRule, ProductServiceErrorCodes.ProductHasHistory);
        await using var verification = CreateDbContext();
        Assert.True(await verification.Products.AnyAsync(product => product.Id == productId));
        Assert.Equal(1, await verification.StockMovements.CountAsync());
    }

    [Fact]
    public async Task CategoryDelete_WhenProductIsAddedAfterPreCheck_ReturnsHasProductsBusinessRule()
    {
        var categoryId = await SeedCategoryAsync();
        var race = Race<Category>(
            EntityState.Deleted,
            async () => await SeedProductAsync(categoryId, RacingSku));
        await using var dbContext = CreateDbContext(race);

        var result = await TestServices.CreateCategoryService(dbContext, NullLogger<CategoryService>.Instance)
            .DeleteAsync(categoryId);

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.BusinessRule, CategoryServiceErrorCodes.CategoryHasProducts);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await using var verification = CreateDbContext();
        Assert.True(await verification.Categories.AnyAsync(category => category.Id == categoryId));
    }

    [Fact]
    public async Task CustomerDelete_WhenOrderIsAddedAfterPreCheck_ReturnsHasOrdersBusinessRule()
    {
        var customerId = await SeedCustomerAsync();
        var race = Race<Customer>(EntityState.Deleted, () => SeedOrderAsync(customerId: customerId));
        await using var dbContext = CreateDbContext(race);

        var result = await TestServices.CreateCustomerService(dbContext, NullLogger<CustomerService>.Instance)
            .DeleteAsync(customerId);

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.BusinessRule, CustomerServiceErrorCodes.CustomerHasOrders);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await using var verification = CreateDbContext();
        Assert.True(await verification.Customers.AnyAsync(customer => customer.Id == customerId));
    }

    [Fact]
    public async Task SupplierDelete_WhenOrderIsAddedAfterPreCheck_ReturnsHasOrdersBusinessRule()
    {
        var supplierId = await SeedSupplierAsync();
        var race = Race<Supplier>(EntityState.Deleted, () => SeedOrderAsync(supplierId: supplierId));
        await using var dbContext = CreateDbContext(race);

        var result = await TestServices.CreateSupplierService(dbContext, NullLogger<SupplierService>.Instance)
            .DeleteAsync(supplierId);

        Assert.True(race.HasFired);
        AssertError(result.Error, ServiceErrorCategory.BusinessRule, SupplierServiceErrorCodes.SupplierHasOrders);
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await using var verification = CreateDbContext();
        Assert.True(await verification.Suppliers.AnyAsync(supplier => supplier.Id == supplierId));
    }

    [Fact]
    public async Task ProductCreate_WhenUnmappedConstraintIsViolated_LogsErrorAndRethrows()
    {
        var categoryId = await SeedCategoryAsync();
        // 547 CHECK ihlali: aynı hata numarası, eşlenmeyen kısıt adı.
        var corruptPrice = new ConcurrentWriteBeforeSaveInterceptor(
            _ => true,
            context =>
            {
                // Domain geçersiz fiyatı reddeder; CHECK kısıtına ulaşmak için değer EF üzerinden doğrudan bozulur.
                context.ChangeTracker.Entries<Product>().Single().Property(product => product.Price).CurrentValue = -1m;
                return Task.CompletedTask;
            });
        await using var dbContext = CreateDbContext(corruptPrice);
        var logger = new RecordingLogger<ProductService>();

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            TestServices.CreateProductService(dbContext, TimeProvider.System, logger).CreateAsync(ValidCreate(categoryId, RacingSku)));

        Assert.Equal("CK_Products_Price_Positive", SqlServerConstraintViolation.FindConstraintName(exception));
        Assert.Same(exception, Assert.Single(logger.Errors));
        Assert.Empty(dbContext.ChangeTracker.Entries());
        await using var verification = CreateDbContext();
        Assert.Equal(0, await verification.Products.CountAsync());
        Assert.False(await verification.StockMovements.AnyAsync());
    }

    private static ConcurrentWriteBeforeSaveInterceptor Race<TEntity>(
        EntityState state,
        Func<Task> concurrentWrite)
        where TEntity : class
    {
        return new ConcurrentWriteBeforeSaveInterceptor(
            context => context.ChangeTracker.Entries<TEntity>().Any(entry => entry.State == state),
            _ => concurrentWrite());
    }

    private async Task<int> SeedCategoryAsync()
    {
        await using var dbContext = CreateDbContext();
        var category = NewCategory("Race Category");
        dbContext.Categories.Add(category);
        await dbContext.SaveChangesAsync();
        return category.Id;
    }

    private async Task DeleteCategoryAsync(int categoryId)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Categories.Where(category => category.Id == categoryId).ExecuteDeleteAsync();
    }

    private async Task<int> SeedProductAsync(int categoryId, string sku)
    {
        await using var dbContext = CreateDbContext();
        var product = NewProduct(categoryId, name: "Race Product", sku: sku, price: 1.00m);
        dbContext.Products.Add(product);
        await dbContext.SaveChangesAsync();
        return product.Id;
    }

    private async Task<int> SeedCustomerAsync()
    {
        await using var dbContext = CreateDbContext();
        var customer = NewCustomer("Race Customer");
        dbContext.Customers.Add(customer);
        await dbContext.SaveChangesAsync();
        return customer.Id;
    }

    private async Task<int> SeedSupplierAsync()
    {
        await using var dbContext = CreateDbContext();
        var supplier = NewSupplier("Race Supplier");
        dbContext.Suppliers.Add(supplier);
        await dbContext.SaveChangesAsync();
        return supplier.Id;
    }

    private async Task SeedOrderAsync(
        int? customerId = null,
        int? supplierId = null,
        int? orderItemProductId = null)
    {
        await using var dbContext = CreateDbContext();
        var party = supplierId.HasValue
            ? OrderParty.Purchase(await dbContext.Suppliers.SingleAsync(supplier => supplier.Id == supplierId.Value))
            : OrderParty.Sale(customerId.HasValue
                ? await dbContext.Customers.SingleAsync(customer => customer.Id == customerId.Value)
                : NewCustomer("Race Order Customer"));
        var product = orderItemProductId.HasValue
            ? await dbContext.Products.SingleAsync(candidate => candidate.Id == orderItemProductId.Value)
            : NewProduct(NewCategory("Race Order Category"), name: "Race Order Product", sku: UniqueSku("RACE-ORDER"));

        dbContext.Orders.Add(NewDraft(party, DefaultDateUtc, (product, 1)));
        await dbContext.SaveChangesAsync();
    }

    private async Task SeedMovementAsync(int productId)
    {
        // Ürün satırına dokunmadan (RowVersion değişmeden) yalnız FK yarışını üretmek için hareket ham SQL ile eklenir;
        // Domain'in AdjustStock'u ürünü de güncelleyeceğinden silme eşzamanlılık çakışmasına dönerdi.
        await using var dbContext = CreateDbContext();
        await RawStockMovements.InsertAsync(
            dbContext,
            productId,
            orderId: null,
            StockMovementType.AdjustmentIn,
            quantity: 1,
            "Race movement",
            DefaultDateUtc);
    }

    private static ProductService CreateProductService(ApplicationDbContext dbContext)
    {
        return TestServices.CreateProductService(dbContext, TimeProvider.System, NullLogger<ProductService>.Instance);
    }

    private static CreateProductRequest ValidCreate(int categoryId, string sku)
    {
        return new CreateProductRequest
        {
            Name = "Created Product",
            Sku = sku,
            Price = 1.00m,
            // Açılış hareketi de aynı kayıtta yazılır; yarış kaybedilirse ikisi birlikte geri alınmalıdır.
            StockQuantity = 6,
            CategoryId = categoryId
        };
    }

    private static UpdateProductRequest ValidUpdate(int categoryId, string sku)
    {
        return new UpdateProductRequest
        {
            Name = "Updated Product",
            Sku = sku,
            Price = 2.00m,
            CategoryId = categoryId
        };
    }

    private static void AssertError(
        ServiceError? error,
        ServiceErrorCategory category,
        string code)
    {
        Assert.NotNull(error);
        Assert.Equal(category, error.Category);
        Assert.Equal(code, error.Code);
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<Exception?> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                Errors.Add(exception);
            }
        }
    }
}
