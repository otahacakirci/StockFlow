using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Web.Services.Categories;
using StockFlow.Web.Services.Common;
using StockFlow.Web.ViewModels.Products;

namespace StockFlow.Web.Services.Products;

/// <summary>
/// Product sorgularını, giriş doğrulamasını ve geçmiş korumalı kalıcılaştırma akışını yönetir.
/// </summary>
internal sealed class ProductService(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<ProductService> logger) : IProductService
{
    private const string OpeningBalanceDescription = "Açılış stoğu.";
    private const int MaximumNameLength = 150;
    private const int MaximumSkuLength = 64;
    private const decimal MaximumDatabaseAmount = 9_999_999_999_999_999.99m;

    public async Task<ServiceResult<ProductListViewModel>> GetListAsync(
        ProductListQueryModel? query = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = NormalizeQuery(query);
        var products = dbContext.Products.AsNoTracking();

        if (normalizedQuery.SearchTerm is not null)
        {
            products = products.Where(product =>
                product.Name.Contains(normalizedQuery.SearchTerm)
                || product.Sku.Contains(normalizedQuery.SearchTerm));
        }

        if (normalizedQuery.CategoryId.HasValue)
        {
            products = products.Where(product =>
                product.CategoryId == normalizedQuery.CategoryId.Value);
        }

        if (normalizedQuery.LowStockOnly)
        {
            products = products.Where(product =>
                product.StockQuantity <= product.MinimumStockQuantity);
        }

        var totalCount = await products.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(normalizedQuery.PageRequest, totalCount);

        var orderedProducts = ApplySort(products, normalizedQuery.SortOrder);
        var items = await orderedProducts
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(product => new ProductViewModel(
                product.Id,
                product.Name,
                product.Sku,
                product.Price,
                product.StockQuantity,
                product.MinimumStockQuantity,
                product.CategoryId,
                product.Category.Name,
                product.StockQuantity <= product.MinimumStockQuantity,
                !product.OrderItems.Any() && !product.StockMovements.Any()))
            .ToListAsync(cancellationToken);

        return ServiceResult<ProductListViewModel>.Success(new ProductListViewModel(
            items,
            normalizedQuery.SearchTerm,
            normalizedQuery.CategoryId,
            normalizedQuery.LowStockOnly,
            normalizedQuery.SortOrder,
            page.Page,
            page.PageSize,
            totalCount,
            page.TotalPages));
    }

    public async Task<ServiceResult<ProductViewModel>> GetByIdAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        var product = await dbContext.Products
            .AsNoTracking()
            .Where(candidate => candidate.Id == productId)
            .Select(candidate => new ProductViewModel(
                candidate.Id,
                candidate.Name,
                candidate.Sku,
                candidate.Price,
                candidate.StockQuantity,
                candidate.MinimumStockQuantity,
                candidate.CategoryId,
                candidate.Category.Name,
                candidate.StockQuantity <= candidate.MinimumStockQuantity,
                !candidate.OrderItems.Any() && !candidate.StockMovements.Any()))
            .SingleOrDefaultAsync(cancellationToken);

        return product is null
            ? ProductNotFound<ProductViewModel>()
            : ServiceResult<ProductViewModel>.Success(product);
    }

    public async Task<ServiceResult<IReadOnlyList<ProductSelectionOptionViewModel>>> GetSelectionOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var options = await dbContext.Products
            .AsNoTracking()
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Sku)
            .ThenBy(product => product.Id)
            .Select(product => new ProductSelectionOptionViewModel(
                product.Id,
                product.Name,
                product.Sku))
            .ToListAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<ProductSelectionOptionViewModel>>.Success(options);
    }

    public async Task<ServiceResult<ProductViewModel>> CreateAsync(
        ProductCreateInputModel? input,
        CancellationToken cancellationToken = default)
    {
        if (input is null)
        {
            return Rejected<ProductViewModel>(
                "create",
                CreateError(
                    ServiceErrorCategory.Validation,
                    ProductServiceErrorCodes.InputRequired,
                    "Ürün bilgileri zorunludur."));
        }

        var validationErrors = ValidateAndNormalizeInput(
            input.Name,
            input.Sku,
            input.Price,
            input.MinimumStockQuantity,
            input.CategoryId,
            out var validatedInput);
        if (input.StockQuantity < 0)
        {
            validationErrors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.StockQuantityInvalid,
                "Başlangıç stok miktarı sıfır veya pozitif olmalıdır.",
                nameof(ProductCreateInputModel.StockQuantity)));
        }

        await AddDuplicateSkuErrorAsync(
            validationErrors,
            validatedInput.Sku,
            excludedProductId: null,
            cancellationToken);
        if (validationErrors.Count > 0)
        {
            return Rejected<ProductViewModel>("create", validationErrors);
        }

        var categoryNameResult = await GetCategoryNameAsync(
            validatedInput.CategoryId,
            cancellationToken);
        if (!categoryNameResult.IsSuccess)
        {
            return ServiceResult<ProductViewModel>.Failure(categoryNameResult.Error!);
        }

        var product = new Product
        {
            Name = validatedInput.Name,
            Sku = validatedInput.Sku,
            Price = validatedInput.Price,
            StockQuantity = input.StockQuantity,
            MinimumStockQuantity = validatedInput.MinimumStockQuantity,
            CategoryId = validatedInput.CategoryId
        };

        // Açılış stoğu defterin ilk kaydıdır; ürünle aynı SaveChangesAsync içinde (tek transaction) yazılır (FR-PROD-07).
        var hasOpeningBalance = input.StockQuantity > 0;
        if (hasOpeningBalance)
        {
            product.StockMovements.Add(new StockMovement
            {
                Product = product,
                OrderId = null,
                Type = StockMovementType.OpeningBalance,
                Quantity = input.StockQuantity,
                Description = OpeningBalanceDescription,
                MovementDate = timeProvider.GetUtcNow().UtcDateTime
            });
        }

        dbContext.Products.Add(product);
        var saveError = await TryPersistChangesAsync(
            "create",
            product,
            new ExpectedSaveFailures(WriteConstraintErrors()),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult<ProductViewModel>.Failure(saveError);
        }

        logger.LogInformation(
            "Product {ProductId} created with opening balance {OpeningQuantity}.",
            product.Id,
            input.StockQuantity);
        return ServiceResult<ProductViewModel>.Success(ToViewModel(
            product,
            categoryNameResult.Value!,
            canDelete: !hasOpeningBalance));
    }

    public async Task<ServiceResult<ProductViewModel>> UpdateAsync(
        int productId,
        ProductUpdateInputModel? input,
        CancellationToken cancellationToken = default)
    {
        var product = await dbContext.Products
            .SingleOrDefaultAsync(candidate => candidate.Id == productId, cancellationToken);
        if (product is null)
        {
            return ProductNotFound<ProductViewModel>();
        }

        if (input is null)
        {
            return Rejected<ProductViewModel>(
                "update",
                CreateError(
                    ServiceErrorCategory.Validation,
                    ProductServiceErrorCodes.InputRequired,
                    "Ürün bilgileri zorunludur."),
                product.Id);
        }

        var validationErrors = ValidateAndNormalizeInput(
            input.Name,
            input.Sku,
            input.Price,
            input.MinimumStockQuantity,
            input.CategoryId,
            out var validatedInput);
        await AddDuplicateSkuErrorAsync(validationErrors, validatedInput.Sku, product.Id, cancellationToken);
        if (validationErrors.Count > 0)
        {
            return Rejected<ProductViewModel>("update", validationErrors, product.Id);
        }

        var categoryNameResult = await GetCategoryNameAsync(
            validatedInput.CategoryId,
            cancellationToken);
        if (!categoryNameResult.IsSuccess)
        {
            return ServiceResult<ProductViewModel>.Failure(categoryNameResult.Error!);
        }

        product.Name = validatedInput.Name;
        product.Sku = validatedInput.Sku;
        product.Price = validatedInput.Price;
        product.MinimumStockQuantity = validatedInput.MinimumStockQuantity;
        product.CategoryId = validatedInput.CategoryId;

        var saveError = await TryPersistChangesAsync(
            "update",
            product,
            new ExpectedSaveFailures(WriteConstraintErrors(), ProductConcurrencyConflictError()),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult<ProductViewModel>.Failure(saveError);
        }

        var canDelete = !await dbContext.OrderItems.AnyAsync(
                item => item.ProductId == product.Id,
                cancellationToken)
            && !await dbContext.StockMovements.AnyAsync(
                movement => movement.ProductId == product.Id,
                cancellationToken);

        logger.LogInformation("Product {ProductId} updated.", product.Id);
        return ServiceResult<ProductViewModel>.Success(ToViewModel(
            product,
            categoryNameResult.Value!,
            canDelete));
    }

    public async Task<ServiceResult> DeleteAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        var product = await dbContext.Products
            .SingleOrDefaultAsync(candidate => candidate.Id == productId, cancellationToken);
        if (product is null)
        {
            return ServiceResult.Failure(ProductNotFoundError());
        }

        var hasOrderItems = await dbContext.OrderItems.AnyAsync(
            item => item.ProductId == product.Id,
            cancellationToken);
        var hasStockMovements = await dbContext.StockMovements.AnyAsync(
            movement => movement.ProductId == product.Id,
            cancellationToken);

        if (hasOrderItems || hasStockMovements)
        {
            logger.LogWarning(
                "Product {ProductId} deletion rejected because history exists. HasOrderItems: {HasOrderItems}; HasStockMovements: {HasStockMovements}.",
                product.Id,
                hasOrderItems,
                hasStockMovements);
            return ServiceResult.Failure(ProductHasHistoryError());
        }

        dbContext.Products.Remove(product);
        var saveError = await TryPersistChangesAsync(
            "delete",
            product,
            new ExpectedSaveFailures(
                new Dictionary<string, ServiceError>
                {
                    [DatabaseConstraintNames.OrderItemProductForeignKey] = ProductHasHistoryError(),
                    [DatabaseConstraintNames.StockMovementProductForeignKey] = ProductHasHistoryError()
                },
                ProductConcurrencyConflictError()),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult.Failure(saveError);
        }

        logger.LogInformation("Product {ProductId} deleted.", productId);
        return ServiceResult.Success();
    }

    private static IOrderedQueryable<Product> ApplySort(
        IQueryable<Product> products,
        ProductSortOrder sortOrder)
    {
        return sortOrder switch
        {
            ProductSortOrder.NameDescending => products
                .OrderByDescending(product => product.Name)
                .ThenByDescending(product => product.Id),
            ProductSortOrder.PriceAscending => products
                .OrderBy(product => product.Price)
                .ThenBy(product => product.Id),
            ProductSortOrder.PriceDescending => products
                .OrderByDescending(product => product.Price)
                .ThenByDescending(product => product.Id),
            ProductSortOrder.StockQuantityAscending => products
                .OrderBy(product => product.StockQuantity)
                .ThenBy(product => product.Id),
            ProductSortOrder.StockQuantityDescending => products
                .OrderByDescending(product => product.StockQuantity)
                .ThenByDescending(product => product.Id),
            _ => products
                .OrderBy(product => product.Name)
                .ThenBy(product => product.Id)
        };
    }

    private async Task<ServiceResult<string>> GetCategoryNameAsync(
        int categoryId,
        CancellationToken cancellationToken)
    {
        var categoryName = await dbContext.Categories
            .AsNoTracking()
            .Where(category => category.Id == categoryId)
            .Select(category => category.Name)
            .SingleOrDefaultAsync(cancellationToken);

        return categoryName is null
            ? ServiceResult<string>.Failure(CategoryNotFoundError())
            : ServiceResult<string>.Success(categoryName);
    }

    private Task<bool> SkuExistsAsync(
        string sku,
        int? excludedProductId,
        CancellationToken cancellationToken)
    {
        return dbContext.Products.AnyAsync(
            product => product.Sku == sku
                && (!excludedProductId.HasValue || product.Id != excludedProductId.Value),
            cancellationToken);
    }

    // Beklenen kısıt ihlali veya eşzamanlılık çakışmasında tipli hatayı döner; diğer hatalar yeniden fırlar.
    private Task<ServiceError?> TryPersistChangesAsync(
        string operation,
        Product product,
        ExpectedSaveFailures expectedFailures,
        CancellationToken cancellationToken)
    {
        var productId = product.Id;
        return TrackedPersistence.TrySaveChangesAsync(
            dbContext,
            expectedFailures,
            (exception, error) => logger.LogWarning(
                exception,
                "Product persistence operation {Operation} for product {ProductId} rejected with error code {ErrorCode}.",
                operation,
                productId,
                error.Code),
            exception => logger.LogError(
                exception,
                "Product persistence operation {Operation} failed for product {ProductId}.",
                operation,
                productId),
            cancellationToken);
    }

    // Ön kontrol ile yazım arasındaki yarışlar, ön kontrolle aynı sonucu üretir (DEC-013).
    private static Dictionary<string, ServiceError> WriteConstraintErrors()
    {
        return new Dictionary<string, ServiceError>
        {
            [DatabaseConstraintNames.ProductSkuUniqueIndex] = DuplicateSkuError(),
            [DatabaseConstraintNames.ProductCategoryForeignKey] = CategoryNotFoundError()
        };
    }

    private static ServiceError CategoryNotFoundError()
    {
        return CreateError(
            ServiceErrorCategory.NotFound,
            CategoryServiceErrorCodes.CategoryNotFound,
            "Kategori bulunamadı.");
    }

    private static ServiceError ProductHasHistoryError()
    {
        return CreateError(
            ServiceErrorCategory.BusinessRule,
            ProductServiceErrorCodes.ProductHasHistory,
            "Sipariş kalemi veya stok hareketi geçmişi bulunan ürün fiziksel olarak silinemez.");
    }

    private static ServiceError ProductConcurrencyConflictError()
    {
        return CreateError(
            ServiceErrorCategory.Conflict,
            ProductServiceErrorCodes.ConcurrencyConflict,
            "Ürün siz işlem yaparken başka bir işlemle değişti. Güncel bilgileri kontrol edip yeniden deneyin.");
    }

    private static NormalizedProductListQuery NormalizeQuery(ProductListQueryModel? query)
    {
        var searchTerm = string.IsNullOrWhiteSpace(query?.SearchTerm)
            ? null
            : query.SearchTerm.Trim();
        var categoryId = query?.CategoryId > 0 ? query.CategoryId : null;
        var sortOrder = query is not null && Enum.IsDefined(query.SortOrder)
            ? query.SortOrder
            : ProductSortOrder.NameAscending;
        var pageRequest = ListPagingPolicy.Normalize(query?.Page, query?.PageSize);

        return new NormalizedProductListQuery(
            searchTerm,
            categoryId,
            query?.LowStockOnly ?? false,
            sortOrder,
            pageRequest);
    }

    private static List<ServiceError> ValidateAndNormalizeInput(
        string? name,
        string? sku,
        decimal price,
        int minimumStockQuantity,
        int categoryId,
        out ValidatedProductInput validatedInput)
    {
        var normalizedName = name?.Trim() ?? string.Empty;
        var normalizedSku = sku?.Trim() ?? string.Empty;
        validatedInput = new ValidatedProductInput(
            normalizedName,
            normalizedSku,
            price,
            minimumStockQuantity,
            categoryId);
        var errors = new List<ServiceError>();

        if (normalizedName.Length == 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.NameRequired,
                "Ürün adı zorunludur.",
                nameof(ProductCreateInputModel.Name)));
        }
        else if (normalizedName.Length > MaximumNameLength)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.NameTooLong,
                $"Ürün adı en fazla {MaximumNameLength} karakter olabilir.",
                nameof(ProductCreateInputModel.Name)));
        }

        if (normalizedSku.Length == 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.SkuRequired,
                "SKU zorunludur.",
                nameof(ProductCreateInputModel.Sku)));
        }
        else if (normalizedSku.Length > MaximumSkuLength)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.SkuTooLong,
                $"SKU en fazla {MaximumSkuLength} karakter olabilir.",
                nameof(ProductCreateInputModel.Sku)));
        }

        if (price <= 0
            || price > MaximumDatabaseAmount
            || decimal.Round(price, 2) != price)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.PriceInvalid,
                "Fiyat pozitif, en fazla iki ondalık basamaklı ve desteklenen tutar aralığında olmalıdır.",
                nameof(ProductCreateInputModel.Price)));
        }

        if (minimumStockQuantity < 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.MinimumStockQuantityInvalid,
                "Minimum stok miktarı sıfır veya pozitif olmalıdır.",
                nameof(ProductCreateInputModel.MinimumStockQuantity)));
        }

        if (categoryId <= 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.CategoryInvalid,
                "Geçerli bir kategori seçilmelidir.",
                nameof(ProductCreateInputModel.CategoryId)));
        }

        return errors;
    }

    // Biçimi geçerli SKU'nun benzersizliği diğer alan hatalarıyla aynı yanıtta bildirilir (NFR-ERR-06).
    private async Task AddDuplicateSkuErrorAsync(
        List<ServiceError> errors,
        string sku,
        int? excludedProductId,
        CancellationToken cancellationToken)
    {
        if (sku.Length is > 0 and <= MaximumSkuLength
            && await SkuExistsAsync(sku, excludedProductId, cancellationToken))
        {
            errors.Add(DuplicateSkuError());
        }
    }

    private ServiceResult<T> Rejected<T>(
        string operation,
        ServiceError error,
        int productId = 0)
    {
        return Rejected<T>(operation, [error], productId);
    }

    private ServiceResult<T> Rejected<T>(
        string operation,
        IReadOnlyList<ServiceError> errors,
        int productId = 0)
    {
        foreach (var error in errors)
        {
            logger.LogWarning(
                "Product operation {Operation} rejected with error code {ErrorCode} for product {ProductId}.",
                operation,
                error.Code,
                productId);
        }

        return ServiceResult<T>.Failure(errors);
    }

    private static ProductViewModel ToViewModel(
        Product product,
        string categoryName,
        bool canDelete = true)
    {
        return new ProductViewModel(
            product.Id,
            product.Name,
            product.Sku,
            product.Price,
            product.StockQuantity,
            product.MinimumStockQuantity,
            product.CategoryId,
            categoryName,
            product.StockQuantity <= product.MinimumStockQuantity,
            canDelete);
    }

    private static ServiceError DuplicateSkuError()
    {
        return CreateError(
            ServiceErrorCategory.Validation,
            ProductServiceErrorCodes.SkuDuplicate,
            "Bu SKU başka bir ürün tarafından kullanılıyor.",
            nameof(ProductCreateInputModel.Sku));
    }

    private static ServiceResult<T> ProductNotFound<T>()
    {
        return ServiceResult<T>.Failure(ProductNotFoundError());
    }

    private static ServiceError ProductNotFoundError()
    {
        return CreateError(
            ServiceErrorCategory.NotFound,
            ProductServiceErrorCodes.ProductNotFound,
            "Ürün bulunamadı.");
    }

    private static ServiceError CreateError(
        ServiceErrorCategory category,
        string code,
        string message,
        string? field = null)
    {
        return new ServiceError(category, code, message, field);
    }

    private sealed record NormalizedProductListQuery(
        string? SearchTerm,
        int? CategoryId,
        bool LowStockOnly,
        ProductSortOrder SortOrder,
        NormalizedPageRequest PageRequest);

    private sealed record ValidatedProductInput(
        string Name,
        string Sku,
        decimal Price,
        int MinimumStockQuantity,
        int CategoryId);
}
