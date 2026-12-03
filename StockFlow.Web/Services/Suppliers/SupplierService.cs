using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Web.Services.Common;
using StockFlow.Web.ViewModels.Suppliers;

namespace StockFlow.Web.Services.Suppliers;

/// <summary>
/// Supplier sorgularını, iletişim alanı doğrulamasını ve sipariş geçmişi korumalı kalıcılaştırma akışını yönetir.
/// </summary>
internal sealed class SupplierService(
    ApplicationDbContext dbContext,
    ILogger<SupplierService> logger) : ISupplierService
{
    private const int MaximumCompanyNameLength = 200;
    private static readonly ContactInformationErrorCodes ContactErrorCodes = new(
        SupplierServiceErrorCodes.EmailTooLong,
        SupplierServiceErrorCodes.EmailInvalid,
        SupplierServiceErrorCodes.PhoneTooLong,
        SupplierServiceErrorCodes.PhoneInvalid,
        SupplierServiceErrorCodes.AddressTooLong);

    public async Task<ServiceResult<SupplierListViewModel>> GetListAsync(
        SupplierListQueryModel? query = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = NormalizeQuery(query);
        var suppliers = dbContext.Suppliers.AsNoTracking();

        if (normalizedQuery.SearchTerm is not null)
        {
            suppliers = suppliers.Where(supplier =>
                supplier.CompanyName.Contains(normalizedQuery.SearchTerm)
                || (supplier.Email != null && supplier.Email.Contains(normalizedQuery.SearchTerm))
                || (supplier.Phone != null && supplier.Phone.Contains(normalizedQuery.SearchTerm)));
        }

        var totalCount = await suppliers.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(normalizedQuery.PageRequest, totalCount);

        var orderedSuppliers = normalizedQuery.SortOrder == SupplierSortOrder.CompanyNameDescending
            ? suppliers.OrderByDescending(supplier => supplier.CompanyName).ThenByDescending(supplier => supplier.Id)
            : suppliers.OrderBy(supplier => supplier.CompanyName).ThenBy(supplier => supplier.Id);

        var items = await orderedSuppliers
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(supplier => new SupplierViewModel(
                supplier.Id,
                supplier.CompanyName,
                supplier.Email,
                supplier.Phone,
                supplier.Address,
                supplier.Orders.Count))
            .ToListAsync(cancellationToken);

        return ServiceResult<SupplierListViewModel>.Success(new SupplierListViewModel(
            items,
            normalizedQuery.SearchTerm,
            normalizedQuery.SortOrder,
            page.Page,
            page.PageSize,
            totalCount,
            page.TotalPages));
    }

    public async Task<ServiceResult<SupplierViewModel>> GetByIdAsync(
        int supplierId,
        CancellationToken cancellationToken = default)
    {
        var supplier = await dbContext.Suppliers
            .AsNoTracking()
            .Where(candidate => candidate.Id == supplierId)
            .Select(candidate => new SupplierViewModel(
                candidate.Id,
                candidate.CompanyName,
                candidate.Email,
                candidate.Phone,
                candidate.Address,
                candidate.Orders.Count))
            .SingleOrDefaultAsync(cancellationToken);

        return supplier is null
            ? SupplierNotFound<SupplierViewModel>()
            : ServiceResult<SupplierViewModel>.Success(supplier);
    }

    public async Task<ServiceResult<IReadOnlyList<SupplierSelectionOptionViewModel>>> GetSelectionOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var options = await dbContext.Suppliers
            .AsNoTracking()
            .OrderBy(supplier => supplier.CompanyName)
            .ThenBy(supplier => supplier.Id)
            .Select(supplier => new SupplierSelectionOptionViewModel(
                supplier.Id,
                supplier.CompanyName))
            .ToListAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<SupplierSelectionOptionViewModel>>.Success(options);
    }

    public async Task<ServiceResult<SupplierViewModel>> CreateAsync(
        SupplierInputModel? input,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateAndNormalizeInput(input, out var validatedInput);
        if (validationErrors.Count > 0)
        {
            return Rejected<SupplierViewModel>("create", validationErrors);
        }

        var supplier = new Supplier
        {
            CompanyName = validatedInput.CompanyName,
            Email = validatedInput.Email,
            Phone = validatedInput.Phone,
            Address = validatedInput.Address
        };

        dbContext.Suppliers.Add(supplier);
        await PersistChangesAsync("create", supplier, cancellationToken);

        logger.LogInformation("Supplier {SupplierId} created.", supplier.Id);
        return ServiceResult<SupplierViewModel>.Success(ToViewModel(supplier, orderCount: 0));
    }

    public async Task<ServiceResult<SupplierViewModel>> UpdateAsync(
        int supplierId,
        SupplierInputModel? input,
        CancellationToken cancellationToken = default)
    {
        var supplier = await dbContext.Suppliers
            .SingleOrDefaultAsync(candidate => candidate.Id == supplierId, cancellationToken);
        if (supplier is null)
        {
            return SupplierNotFound<SupplierViewModel>();
        }

        var validationErrors = ValidateAndNormalizeInput(input, out var validatedInput);
        if (validationErrors.Count > 0)
        {
            return Rejected<SupplierViewModel>("update", validationErrors, supplier.Id);
        }

        var orderCount = await dbContext.Orders.CountAsync(
            order => order.SupplierId == supplier.Id,
            cancellationToken);

        supplier.CompanyName = validatedInput.CompanyName;
        supplier.Email = validatedInput.Email;
        supplier.Phone = validatedInput.Phone;
        supplier.Address = validatedInput.Address;

        await PersistChangesAsync("update", supplier, cancellationToken);

        logger.LogInformation("Supplier {SupplierId} updated.", supplier.Id);
        return ServiceResult<SupplierViewModel>.Success(ToViewModel(supplier, orderCount));
    }

    public async Task<ServiceResult> DeleteAsync(
        int supplierId,
        CancellationToken cancellationToken = default)
    {
        var supplier = await dbContext.Suppliers
            .SingleOrDefaultAsync(candidate => candidate.Id == supplierId, cancellationToken);
        if (supplier is null)
        {
            return ServiceResult.Failure(SupplierNotFoundError());
        }

        if (await dbContext.Orders.AnyAsync(
                order => order.SupplierId == supplier.Id,
                cancellationToken))
        {
            logger.LogWarning(
                "Supplier {SupplierId} deletion rejected because order history exists.",
                supplier.Id);
            return ServiceResult.Failure(SupplierHasOrdersError());
        }

        dbContext.Suppliers.Remove(supplier);
        var saveError = await TrackedPersistence.TrySaveChangesAsync(
            dbContext,
            new ExpectedSaveFailures(new Dictionary<string, ServiceError>
            {
                [DatabaseConstraintNames.OrderSupplierForeignKey] = SupplierHasOrdersError()
            }),
            (exception, error) => logger.LogWarning(
                exception,
                "Supplier {SupplierId} deletion rejected with error code {ErrorCode}.",
                supplierId,
                error.Code),
            exception => logger.LogError(
                exception,
                "Supplier persistence operation {Operation} failed for supplier {SupplierId}.",
                "delete",
                supplierId),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult.Failure(saveError);
        }

        logger.LogInformation("Supplier {SupplierId} deleted.", supplierId);
        return ServiceResult.Success();
    }

    private async Task PersistChangesAsync(
        string operation,
        Supplier supplier,
        CancellationToken cancellationToken)
    {
        await TrackedPersistence.SaveChangesAsync(
            dbContext,
            exception => logger.LogError(
                exception,
                "Supplier persistence operation {Operation} failed for supplier {SupplierId}.",
                operation,
                supplier.Id),
            cancellationToken);
    }

    private static NormalizedSupplierListQuery NormalizeQuery(SupplierListQueryModel? query)
    {
        var searchTerm = string.IsNullOrWhiteSpace(query?.SearchTerm)
            ? null
            : query.SearchTerm.Trim();
        var sortOrder = query is not null && Enum.IsDefined(query.SortOrder)
            ? query.SortOrder
            : SupplierSortOrder.CompanyNameAscending;
        var pageRequest = ListPagingPolicy.Normalize(query?.Page, query?.PageSize);

        return new NormalizedSupplierListQuery(
            searchTerm,
            sortOrder,
            pageRequest);
    }

    private static IReadOnlyList<ServiceError> ValidateAndNormalizeInput(
        SupplierInputModel? input,
        out ValidatedSupplierInput validatedInput)
    {
        validatedInput = ValidatedSupplierInput.Empty;

        if (input is null)
        {
            return
            [
                CreateError(
                    ServiceErrorCategory.Validation,
                    SupplierServiceErrorCodes.InputRequired,
                    "Tedarikçi bilgileri zorunludur.")
            ];
        }

        var errors = new List<ServiceError>();
        var companyName = input.CompanyName?.Trim() ?? string.Empty;

        if (companyName.Length == 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                SupplierServiceErrorCodes.CompanyNameRequired,
                "Şirket adı zorunludur.",
                nameof(SupplierInputModel.CompanyName)));
        }
        else if (companyName.Length > MaximumCompanyNameLength)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                SupplierServiceErrorCodes.CompanyNameTooLong,
                $"Şirket adı en fazla {MaximumCompanyNameLength} karakter olabilir.",
                nameof(SupplierInputModel.CompanyName)));
        }

        var contactResult = ContactInformationPolicy.ValidateAndNormalize(
            input.Email,
            input.Phone,
            input.Address,
            ContactErrorCodes);
        errors.AddRange(contactResult.Errors);
        if (errors.Count > 0)
        {
            return errors;
        }

        var contact = contactResult.Value!;
        validatedInput = new ValidatedSupplierInput(
            companyName,
            contact.Email,
            contact.Phone,
            contact.Address);

        return [];
    }

    private ServiceResult<T> Rejected<T>(
        string operation,
        IReadOnlyList<ServiceError> errors,
        int supplierId = 0)
    {
        foreach (var error in errors)
        {
            logger.LogWarning(
                "Supplier operation {Operation} rejected with error code {ErrorCode} for supplier {SupplierId}.",
                operation,
                error.Code,
                supplierId);
        }

        return ServiceResult<T>.Failure(errors);
    }

    private static SupplierViewModel ToViewModel(Supplier supplier, int orderCount)
    {
        return new SupplierViewModel(
            supplier.Id,
            supplier.CompanyName,
            supplier.Email,
            supplier.Phone,
            supplier.Address,
            orderCount);
    }

    private static ServiceError SupplierHasOrdersError()
    {
        return CreateError(
            ServiceErrorCategory.BusinessRule,
            SupplierServiceErrorCodes.SupplierHasOrders,
            "Sipariş geçmişi bulunan tedarikçi fiziksel olarak silinemez.");
    }

    private static ServiceResult<T> SupplierNotFound<T>()
    {
        return ServiceResult<T>.Failure(SupplierNotFoundError());
    }

    private static ServiceError SupplierNotFoundError()
    {
        return CreateError(
            ServiceErrorCategory.NotFound,
            SupplierServiceErrorCodes.SupplierNotFound,
            "Tedarikçi bulunamadı.");
    }

    private static ServiceError CreateError(
        ServiceErrorCategory category,
        string code,
        string message,
        string? field = null)
    {
        return new ServiceError(category, code, message, field);
    }

    private sealed record NormalizedSupplierListQuery(
        string? SearchTerm,
        SupplierSortOrder SortOrder,
        NormalizedPageRequest PageRequest);

    private sealed record ValidatedSupplierInput(
        string CompanyName,
        string? Email,
        string? Phone,
        string? Address)
    {
        public static ValidatedSupplierInput Empty { get; } = new(string.Empty, null, null, null);
    }
}
