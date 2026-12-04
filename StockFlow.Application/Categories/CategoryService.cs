using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Categories;

/// <summary>
/// Category sorgularını, giriş doğrulamasını ve ilişki korumalı kalıcılaştırma akışını yönetir.
/// </summary>
internal sealed class CategoryService(
    ICategoryRepository categories,
    ICategoryQueries categoryQueries,
    ILogger<CategoryService> logger) : ICategoryService
{
    private const int MaximumNameLength = Category.MaximumNameLength;

    public async Task<CategoryListResponse> GetListAsync(
        CategoryListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await categoryQueries.ListAsync(criteria, cancellationToken);

        return new CategoryListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages);
    }

    public async Task<ServiceResult<CategoryResponse>> GetByIdAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        var category = await categoryQueries.FindAsync(categoryId, cancellationToken);

        return category is null
            ? CategoryNotFound<CategoryResponse>()
            : ServiceResult<CategoryResponse>.Success(category);
    }

    public Task<IReadOnlyList<CategorySelectionOptionResponse>> GetSelectionOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        return categoryQueries.ListSelectionOptionsAsync(cancellationToken);
    }

    public async Task<ServiceResult<CategoryResponse>> CreateAsync(
        CategoryRequest? input,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateAndNormalizeName(input, out var normalizedName);
        if (validationError is not null)
        {
            logger.LogWarning(
                "Category creation rejected with error code {ErrorCode}.",
                validationError.Code);
            return ServiceResult<CategoryResponse>.Failure(validationError);
        }

        var category = Category.Create(normalizedName);
        categories.Add(category);
        await PersistChangesAsync("create", category, cancellationToken);

        logger.LogInformation("Category {CategoryId} created.", category.Id);
        return ServiceResult<CategoryResponse>.Success(ToResponse(category, productCount: 0));
    }

    public async Task<ServiceResult<CategoryResponse>> UpdateAsync(
        int categoryId,
        CategoryRequest? input,
        CancellationToken cancellationToken = default)
    {
        var category = await categories.FindAsync(categoryId, cancellationToken);

        if (category is null)
        {
            return CategoryNotFound<CategoryResponse>();
        }

        var validationError = ValidateAndNormalizeName(input, out var normalizedName);
        if (validationError is not null)
        {
            logger.LogWarning(
                "Category {CategoryId} update rejected with error code {ErrorCode}.",
                category.Id,
                validationError.Code);
            return ServiceResult<CategoryResponse>.Failure(validationError);
        }

        var productCount = await categories.CountProductsAsync(category.Id, cancellationToken);

        category.Rename(normalizedName);
        await PersistChangesAsync("update", category, cancellationToken);

        logger.LogInformation("Category {CategoryId} updated.", category.Id);
        return ServiceResult<CategoryResponse>.Success(ToResponse(category, productCount));
    }

    public async Task<ServiceResult> DeleteAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        var category = await categories.FindAsync(categoryId, cancellationToken);

        if (category is null)
        {
            return ServiceResult.Failure(CreateError(
                ServiceErrorCategory.NotFound,
                CategoryServiceErrorCodes.CategoryNotFound,
                "Kategori bulunamadı."));
        }

        if (await categories.HasProductsAsync(category.Id, cancellationToken))
        {
            logger.LogWarning(
                "Category {CategoryId} deletion rejected because products exist.",
                category.Id);
            return ServiceResult.Failure(CategoryHasProductsError());
        }

        categories.Remove(category);
        var saveError = await TrackedPersistence.TrySaveChangesAsync(
            categories,
            new ExpectedSaveFailures(new Dictionary<PersistenceConstraint, ServiceError>
            {
                [PersistenceConstraint.ProductCategoryReference] = CategoryHasProductsError()
            }),
            (exception, error) => logger.LogWarning(
                exception,
                "Category {CategoryId} deletion rejected with error code {ErrorCode}.",
                categoryId,
                error.Code),
            exception => logger.LogError(
                exception,
                "Category persistence operation {Operation} failed for category {CategoryId}.",
                "delete",
                categoryId),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult.Failure(saveError);
        }

        logger.LogInformation("Category {CategoryId} deleted.", categoryId);
        return ServiceResult.Success();
    }

    private async Task PersistChangesAsync(
        string operation,
        Category category,
        CancellationToken cancellationToken)
    {
        await TrackedPersistence.SaveChangesAsync(
            categories,
            exception => logger.LogError(
                exception,
                "Category persistence operation {Operation} failed for category {CategoryId}.",
                operation,
                category.Id),
            cancellationToken);
    }

    private static CategoryListCriteria NormalizeQuery(CategoryListRequest? query)
    {
        return new CategoryListCriteria(
            ListQueryPolicy.NormalizeSearchTerm(query?.SearchTerm),
            ListQueryPolicy.NormalizeSortOrder(query?.SortOrder, CategorySortOrder.NameAscending),
            ListPagingPolicy.Normalize(query?.Page, query?.PageSize));
    }

    private static ServiceError? ValidateAndNormalizeName(
        CategoryRequest? input,
        out string normalizedName)
    {
        normalizedName = string.Empty;

        if (input is null)
        {
            return CreateError(
                ServiceErrorCategory.Validation,
                CategoryServiceErrorCodes.InputRequired,
                "Kategori bilgileri zorunludur.");
        }

        normalizedName = input.Name?.Trim() ?? string.Empty;
        if (normalizedName.Length == 0)
        {
            return CreateError(
                ServiceErrorCategory.Validation,
                CategoryServiceErrorCodes.NameRequired,
                "Kategori adı zorunludur.",
                nameof(CategoryRequest.Name));
        }

        if (normalizedName.Length > MaximumNameLength)
        {
            return CreateError(
                ServiceErrorCategory.Validation,
                CategoryServiceErrorCodes.NameTooLong,
                $"Kategori adı en fazla {MaximumNameLength} karakter olabilir.",
                nameof(CategoryRequest.Name));
        }

        return null;
    }

    private static CategoryResponse ToResponse(Category category, int productCount)
    {
        return new CategoryResponse(category.Id, category.Name, productCount);
    }

    private static ServiceError CategoryHasProductsError()
    {
        return CreateError(
            ServiceErrorCategory.BusinessRule,
            CategoryServiceErrorCodes.CategoryHasProducts,
            "Bağlı ürünü bulunan kategori fiziksel olarak silinemez.");
    }

    private static ServiceResult<T> CategoryNotFound<T>()
    {
        return ServiceResult<T>.Failure(CreateError(
            ServiceErrorCategory.NotFound,
            CategoryServiceErrorCodes.CategoryNotFound,
            "Kategori bulunamadı."));
    }

    private static ServiceError CreateError(
        ServiceErrorCategory category,
        string code,
        string message,
        string? field = null)
    {
        return new ServiceError(category, code, message, field);
    }
}
