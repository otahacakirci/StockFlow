using Microsoft.Extensions.Logging;
using StockFlow.Application.Categories;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Products;

/// <summary>
/// Product sorgularını, giriş doğrulamasını ve geçmiş korumalı kalıcılaştırma akışını yönetir.
/// </summary>
internal sealed class ProductService(
    IProductRepository products,
    ICategoryRepository categories,
    IProductQueries productQueries,
    TimeProvider timeProvider,
    ILogger<ProductService> logger) : IProductService
{
    private const string OpeningBalanceDescription = "Açılış stoğu.";
    private const int MaximumNameLength = 150;
    private const int MaximumSkuLength = 64;
    private const decimal MaximumDatabaseAmount = 9_999_999_999_999_999.99m;

    public async Task<ServiceResult<ProductListResponse>> GetListAsync(
        ProductListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await productQueries.ListAsync(criteria, cancellationToken);

        return ServiceResult<ProductListResponse>.Success(new ProductListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.CategoryId,
            criteria.LowStockOnly,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages));
    }

    public async Task<ServiceResult<ProductResponse>> GetByIdAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        var product = await productQueries.FindAsync(productId, cancellationToken);

        return product is null
            ? ProductNotFound<ProductResponse>()
            : ServiceResult<ProductResponse>.Success(product);
    }

    public async Task<ServiceResult<IReadOnlyList<ProductSelectionOptionResponse>>> GetSelectionOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var options = await productQueries.ListSelectionOptionsAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<ProductSelectionOptionResponse>>.Success(options);
    }

    public async Task<ServiceResult<ProductResponse>> CreateAsync(
        CreateProductRequest? input,
        CancellationToken cancellationToken = default)
    {
        if (input is null)
        {
            return Rejected<ProductResponse>(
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
                nameof(CreateProductRequest.StockQuantity)));
        }

        await AddDuplicateSkuErrorAsync(
            validationErrors,
            validatedInput.Sku,
            excludedProductId: null,
            cancellationToken);
        if (validationErrors.Count > 0)
        {
            return Rejected<ProductResponse>("create", validationErrors);
        }

        var categoryNameResult = await GetCategoryNameAsync(
            validatedInput.CategoryId,
            cancellationToken);
        if (!categoryNameResult.IsSuccess)
        {
            return ServiceResult<ProductResponse>.Failure(categoryNameResult.Error!);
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

        products.Add(product);
        var saveError = await TryPersistChangesAsync(
            "create",
            product,
            new ExpectedSaveFailures(WriteConstraintErrors()),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult<ProductResponse>.Failure(saveError);
        }

        logger.LogInformation(
            "Product {ProductId} created with opening balance {OpeningQuantity}.",
            product.Id,
            input.StockQuantity);
        return ServiceResult<ProductResponse>.Success(ToResponse(
            product,
            categoryNameResult.Value!,
            canDelete: !hasOpeningBalance));
    }

    public async Task<ServiceResult<ProductResponse>> UpdateAsync(
        int productId,
        UpdateProductRequest? input,
        CancellationToken cancellationToken = default)
    {
        var product = await products.FindAsync(productId, cancellationToken);
        if (product is null)
        {
            return ProductNotFound<ProductResponse>();
        }

        if (input is null)
        {
            return Rejected<ProductResponse>(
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
            return Rejected<ProductResponse>("update", validationErrors, product.Id);
        }

        var categoryNameResult = await GetCategoryNameAsync(
            validatedInput.CategoryId,
            cancellationToken);
        if (!categoryNameResult.IsSuccess)
        {
            return ServiceResult<ProductResponse>.Failure(categoryNameResult.Error!);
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
            return ServiceResult<ProductResponse>.Failure(saveError);
        }

        var canDelete = !await products.HasOrderItemsAsync(product.Id, cancellationToken)
            && !await products.HasStockMovementsAsync(product.Id, cancellationToken);

        logger.LogInformation("Product {ProductId} updated.", product.Id);
        return ServiceResult<ProductResponse>.Success(ToResponse(
            product,
            categoryNameResult.Value!,
            canDelete));
    }

    public async Task<ServiceResult> DeleteAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        var product = await products.FindAsync(productId, cancellationToken);
        if (product is null)
        {
            return ServiceResult.Failure(ProductNotFoundError());
        }

        var hasOrderItems = await products.HasOrderItemsAsync(product.Id, cancellationToken);
        var hasStockMovements = await products.HasStockMovementsAsync(product.Id, cancellationToken);

        if (hasOrderItems || hasStockMovements)
        {
            logger.LogWarning(
                "Product {ProductId} deletion rejected because history exists. HasOrderItems: {HasOrderItems}; HasStockMovements: {HasStockMovements}.",
                product.Id,
                hasOrderItems,
                hasStockMovements);
            return ServiceResult.Failure(ProductHasHistoryError());
        }

        products.Remove(product);
        var saveError = await TryPersistChangesAsync(
            "delete",
            product,
            new ExpectedSaveFailures(
                new Dictionary<PersistenceConstraint, ServiceError>
                {
                    [PersistenceConstraint.OrderItemProductReference] = ProductHasHistoryError(),
                    [PersistenceConstraint.StockMovementProductReference] = ProductHasHistoryError()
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

    private async Task<ServiceResult<string>> GetCategoryNameAsync(
        int categoryId,
        CancellationToken cancellationToken)
    {
        var categoryName = await categories.FindNameAsync(categoryId, cancellationToken);

        return categoryName is null
            ? ServiceResult<string>.Failure(CategoryNotFoundError())
            : ServiceResult<string>.Success(categoryName);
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
            products,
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
    private static Dictionary<PersistenceConstraint, ServiceError> WriteConstraintErrors()
    {
        return new Dictionary<PersistenceConstraint, ServiceError>
        {
            [PersistenceConstraint.ProductSkuUnique] = DuplicateSkuError(),
            [PersistenceConstraint.ProductCategoryReference] = CategoryNotFoundError()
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

    private static ProductListCriteria NormalizeQuery(ProductListRequest? query)
    {
        var searchTerm = string.IsNullOrWhiteSpace(query?.SearchTerm)
            ? null
            : query.SearchTerm.Trim();
        var categoryId = query?.CategoryId > 0 ? query.CategoryId : null;
        var sortOrder = query is not null && Enum.IsDefined(query.SortOrder)
            ? query.SortOrder
            : ProductSortOrder.NameAscending;
        var pageRequest = ListPagingPolicy.Normalize(query?.Page, query?.PageSize);

        return new ProductListCriteria(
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
                nameof(CreateProductRequest.Name)));
        }
        else if (normalizedName.Length > MaximumNameLength)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.NameTooLong,
                $"Ürün adı en fazla {MaximumNameLength} karakter olabilir.",
                nameof(CreateProductRequest.Name)));
        }

        if (normalizedSku.Length == 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.SkuRequired,
                "SKU zorunludur.",
                nameof(CreateProductRequest.Sku)));
        }
        else if (normalizedSku.Length > MaximumSkuLength)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.SkuTooLong,
                $"SKU en fazla {MaximumSkuLength} karakter olabilir.",
                nameof(CreateProductRequest.Sku)));
        }

        if (price <= 0
            || price > MaximumDatabaseAmount
            || decimal.Round(price, 2) != price)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.PriceInvalid,
                "Fiyat pozitif, en fazla iki ondalık basamaklı ve desteklenen tutar aralığında olmalıdır.",
                nameof(CreateProductRequest.Price)));
        }

        if (minimumStockQuantity < 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.MinimumStockQuantityInvalid,
                "Minimum stok miktarı sıfır veya pozitif olmalıdır.",
                nameof(CreateProductRequest.MinimumStockQuantity)));
        }

        if (categoryId <= 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                ProductServiceErrorCodes.CategoryInvalid,
                "Geçerli bir kategori seçilmelidir.",
                nameof(CreateProductRequest.CategoryId)));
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
            && await products.SkuExistsAsync(sku, excludedProductId, cancellationToken))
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

    private static ProductResponse ToResponse(
        Product product,
        string categoryName,
        bool canDelete = true)
    {
        return new ProductResponse(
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
            nameof(CreateProductRequest.Sku));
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

    private sealed record ValidatedProductInput(
        string Name,
        string Sku,
        decimal Price,
        int MinimumStockQuantity,
        int CategoryId);
}
