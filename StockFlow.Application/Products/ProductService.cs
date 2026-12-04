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
    private const int MaximumNameLength = Product.MaximumNameLength;
    private const int MaximumSkuLength = Product.MaximumSkuLength;

    public async Task<ProductListResponse> GetListAsync(
        ProductListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await productQueries.ListAsync(criteria, cancellationToken);

        return new ProductListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.CategoryId,
            criteria.LowStockOnly,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages);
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

        var categoryName = await categories.FindNameAsync(validatedInput.CategoryId, cancellationToken);
        if (categoryName is null)
        {
            return ServiceResult<ProductResponse>.Failure(CategoryNotFoundError());
        }

        // Açılış stoğu defterin ilk kaydıdır; Product.Create onu ürünle birlikte ekler ve ikisi aynı SaveChangesAsync
        // içinde (tek transaction) yazılır (FR-PROD-07).
        var product = Product.Create(
            validatedInput.Name,
            validatedInput.Sku,
            validatedInput.Price,
            validatedInput.MinimumStockQuantity,
            validatedInput.CategoryId,
            input.StockQuantity,
            timeProvider.GetUtcNow().UtcDateTime);
        var hasOpeningBalance = input.StockQuantity > 0;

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
            categoryName,
            canDelete: !hasOpeningBalance));
    }

    public async Task<ServiceResult> UpdateAsync(
        int productId,
        UpdateProductRequest? input,
        CancellationToken cancellationToken = default)
    {
        var product = await products.FindAsync(productId, cancellationToken);
        if (product is null)
        {
            return ServiceResult.Failure(ProductNotFoundError());
        }

        if (input is null)
        {
            return ServiceResult.Failure(LogRejections(
                "update",
                [
                    CreateError(
                        ServiceErrorCategory.Validation,
                        ProductServiceErrorCodes.InputRequired,
                        "Ürün bilgileri zorunludur.")
                ],
                product.Id));
        }

        // DEC-019: form açıldıktan sonra değişen ürün üzerine yazılmaz. Okuma ile kayıt arasındaki yarışı EF'in satır
        // sürümü denetimi yakalar; izlenen özgün sürüm burada beklenen sürüme eşittir.
        if (!RowVersionToken.Matches(product.RowVersion, input.RowVersion))
        {
            logger.LogWarning(
                "Product {ProductId} update rejected because the expected row version is stale.",
                product.Id);
            products.DiscardChanges();
            return ServiceResult.Failure(ProductConcurrencyConflictError());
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
            return ServiceResult.Failure(LogRejections("update", validationErrors, product.Id));
        }

        if (await categories.FindNameAsync(validatedInput.CategoryId, cancellationToken) is null)
        {
            return ServiceResult.Failure(CategoryNotFoundError());
        }

        product.UpdateDetails(
            validatedInput.Name,
            validatedInput.Sku,
            validatedInput.Price,
            validatedInput.MinimumStockQuantity,
            validatedInput.CategoryId);

        var saveError = await TryPersistChangesAsync(
            "update",
            product,
            new ExpectedSaveFailures(WriteConstraintErrors(), ProductConcurrencyConflictError()),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult.Failure(saveError);
        }

        logger.LogInformation("Product {ProductId} updated.", product.Id);
        return ServiceResult.Success();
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
            "Kategori bulunamadı.",
            nameof(CreateProductRequest.CategoryId));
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
            "Ürün siz açtıktan sonra başka bir işlemle değişti. Güncel bilgileri kontrol edip yeniden deneyin.");
    }

    private static ProductListCriteria NormalizeQuery(ProductListRequest? query)
    {
        return new ProductListCriteria(
            ListQueryPolicy.NormalizeSearchTerm(query?.SearchTerm),
            query?.CategoryId > 0 ? query.CategoryId : null,
            query?.LowStockOnly ?? false,
            ListQueryPolicy.NormalizeSortOrder(query?.SortOrder, ProductSortOrder.NameAscending),
            ListPagingPolicy.Normalize(query?.Page, query?.PageSize));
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

        if (!MonetaryAmount.IsValidPositive(price))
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
        return ServiceResult<T>.Failure(LogRejections(operation, errors, productId));
    }

    private IReadOnlyList<ServiceError> LogRejections(
        string operation,
        IReadOnlyList<ServiceError> errors,
        int productId)
    {
        foreach (var error in errors)
        {
            logger.LogWarning(
                "Product operation {Operation} rejected with error code {ErrorCode} for product {ProductId}.",
                operation,
                error.Code,
                productId);
        }

        return errors;
    }

    private static ProductResponse ToResponse(
        Product product,
        string categoryName,
        bool canDelete)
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
            canDelete,
            RowVersionToken.Format(product.RowVersion));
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
