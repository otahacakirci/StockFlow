using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Suppliers;

/// <summary>
/// Supplier sorgularını, iletişim alanı doğrulamasını ve sipariş geçmişi korumalı kalıcılaştırma akışını yönetir.
/// </summary>
internal sealed class SupplierService(
    ISupplierRepository suppliers,
    ISupplierQueries supplierQueries,
    ILogger<SupplierService> logger) : ISupplierService
{
    private const int MaximumCompanyNameLength = 200;
    private static readonly ContactInformationErrorCodes ContactErrorCodes = new(
        SupplierServiceErrorCodes.EmailTooLong,
        SupplierServiceErrorCodes.EmailInvalid,
        SupplierServiceErrorCodes.PhoneTooLong,
        SupplierServiceErrorCodes.PhoneInvalid,
        SupplierServiceErrorCodes.AddressTooLong);

    public async Task<ServiceResult<SupplierListResponse>> GetListAsync(
        SupplierListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await supplierQueries.ListAsync(criteria, cancellationToken);

        return ServiceResult<SupplierListResponse>.Success(new SupplierListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages));
    }

    public async Task<ServiceResult<SupplierResponse>> GetByIdAsync(
        int supplierId,
        CancellationToken cancellationToken = default)
    {
        var supplier = await supplierQueries.FindAsync(supplierId, cancellationToken);

        return supplier is null
            ? SupplierNotFound<SupplierResponse>()
            : ServiceResult<SupplierResponse>.Success(supplier);
    }

    public async Task<ServiceResult<IReadOnlyList<SupplierSelectionOptionResponse>>> GetSelectionOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var options = await supplierQueries.ListSelectionOptionsAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<SupplierSelectionOptionResponse>>.Success(options);
    }

    public async Task<ServiceResult<SupplierResponse>> CreateAsync(
        SupplierRequest? input,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateAndNormalizeInput(input, out var validatedInput);
        if (validationErrors.Count > 0)
        {
            return Rejected<SupplierResponse>("create", validationErrors);
        }

        var supplier = new Supplier
        {
            CompanyName = validatedInput.CompanyName,
            Email = validatedInput.Email,
            Phone = validatedInput.Phone,
            Address = validatedInput.Address
        };

        suppliers.Add(supplier);
        await PersistChangesAsync("create", supplier, cancellationToken);

        logger.LogInformation("Supplier {SupplierId} created.", supplier.Id);
        return ServiceResult<SupplierResponse>.Success(ToResponse(supplier, orderCount: 0));
    }

    public async Task<ServiceResult<SupplierResponse>> UpdateAsync(
        int supplierId,
        SupplierRequest? input,
        CancellationToken cancellationToken = default)
    {
        var supplier = await suppliers.FindAsync(supplierId, cancellationToken);
        if (supplier is null)
        {
            return SupplierNotFound<SupplierResponse>();
        }

        var validationErrors = ValidateAndNormalizeInput(input, out var validatedInput);
        if (validationErrors.Count > 0)
        {
            return Rejected<SupplierResponse>("update", validationErrors, supplier.Id);
        }

        var orderCount = await suppliers.CountOrdersAsync(supplier.Id, cancellationToken);

        supplier.CompanyName = validatedInput.CompanyName;
        supplier.Email = validatedInput.Email;
        supplier.Phone = validatedInput.Phone;
        supplier.Address = validatedInput.Address;

        await PersistChangesAsync("update", supplier, cancellationToken);

        logger.LogInformation("Supplier {SupplierId} updated.", supplier.Id);
        return ServiceResult<SupplierResponse>.Success(ToResponse(supplier, orderCount));
    }

    public async Task<ServiceResult> DeleteAsync(
        int supplierId,
        CancellationToken cancellationToken = default)
    {
        var supplier = await suppliers.FindAsync(supplierId, cancellationToken);
        if (supplier is null)
        {
            return ServiceResult.Failure(SupplierNotFoundError());
        }

        if (await suppliers.HasOrdersAsync(supplier.Id, cancellationToken))
        {
            logger.LogWarning(
                "Supplier {SupplierId} deletion rejected because order history exists.",
                supplier.Id);
            return ServiceResult.Failure(SupplierHasOrdersError());
        }

        suppliers.Remove(supplier);
        var saveError = await TrackedPersistence.TrySaveChangesAsync(
            suppliers,
            new ExpectedSaveFailures(new Dictionary<PersistenceConstraint, ServiceError>
            {
                [PersistenceConstraint.OrderSupplierReference] = SupplierHasOrdersError()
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
            suppliers,
            exception => logger.LogError(
                exception,
                "Supplier persistence operation {Operation} failed for supplier {SupplierId}.",
                operation,
                supplier.Id),
            cancellationToken);
    }

    private static SupplierListCriteria NormalizeQuery(SupplierListRequest? query)
    {
        var searchTerm = string.IsNullOrWhiteSpace(query?.SearchTerm)
            ? null
            : query.SearchTerm.Trim();
        var sortOrder = query is not null && Enum.IsDefined(query.SortOrder)
            ? query.SortOrder
            : SupplierSortOrder.CompanyNameAscending;
        var pageRequest = ListPagingPolicy.Normalize(query?.Page, query?.PageSize);

        return new SupplierListCriteria(
            searchTerm,
            sortOrder,
            pageRequest);
    }

    private static IReadOnlyList<ServiceError> ValidateAndNormalizeInput(
        SupplierRequest? input,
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
                nameof(SupplierRequest.CompanyName)));
        }
        else if (companyName.Length > MaximumCompanyNameLength)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                SupplierServiceErrorCodes.CompanyNameTooLong,
                $"Şirket adı en fazla {MaximumCompanyNameLength} karakter olabilir.",
                nameof(SupplierRequest.CompanyName)));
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

    private static SupplierResponse ToResponse(Supplier supplier, int orderCount)
    {
        return new SupplierResponse(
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

    private sealed record ValidatedSupplierInput(
        string CompanyName,
        string? Email,
        string? Phone,
        string? Address)
    {
        public static ValidatedSupplierInput Empty { get; } = new(string.Empty, null, null, null);
    }
}
