using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Customers;

/// <summary>
/// Customer sorgularını, iletişim alanı doğrulamasını ve sipariş geçmişi korumalı kalıcılaştırma akışını yönetir.
/// </summary>
internal sealed class CustomerService(
    ICustomerRepository customers,
    ICustomerQueries customerQueries,
    ILogger<CustomerService> logger) : ICustomerService
{
    private const int MaximumNameLength = 150;
    private static readonly ContactInformationErrorCodes ContactErrorCodes = new(
        CustomerServiceErrorCodes.EmailTooLong,
        CustomerServiceErrorCodes.EmailInvalid,
        CustomerServiceErrorCodes.PhoneTooLong,
        CustomerServiceErrorCodes.PhoneInvalid,
        CustomerServiceErrorCodes.AddressTooLong);

    public async Task<ServiceResult<CustomerListResponse>> GetListAsync(
        CustomerListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await customerQueries.ListAsync(criteria, cancellationToken);

        return ServiceResult<CustomerListResponse>.Success(new CustomerListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages));
    }

    public async Task<ServiceResult<CustomerResponse>> GetByIdAsync(
        int customerId,
        CancellationToken cancellationToken = default)
    {
        var customer = await customerQueries.FindAsync(customerId, cancellationToken);

        return customer is null
            ? CustomerNotFound<CustomerResponse>()
            : ServiceResult<CustomerResponse>.Success(customer);
    }

    public async Task<ServiceResult<IReadOnlyList<CustomerSelectionOptionResponse>>> GetSelectionOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var options = await customerQueries.ListSelectionOptionsAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<CustomerSelectionOptionResponse>>.Success(options);
    }

    public async Task<ServiceResult<CustomerResponse>> CreateAsync(
        CustomerRequest? input,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateAndNormalizeInput(input, out var validatedInput);
        if (validationErrors.Count > 0)
        {
            return Rejected<CustomerResponse>("create", validationErrors);
        }

        var customer = new Customer
        {
            Name = validatedInput.Name,
            Email = validatedInput.Email,
            Phone = validatedInput.Phone,
            Address = validatedInput.Address
        };

        customers.Add(customer);
        await PersistChangesAsync("create", customer, cancellationToken);

        logger.LogInformation("Customer {CustomerId} created.", customer.Id);
        return ServiceResult<CustomerResponse>.Success(ToResponse(customer, orderCount: 0));
    }

    public async Task<ServiceResult<CustomerResponse>> UpdateAsync(
        int customerId,
        CustomerRequest? input,
        CancellationToken cancellationToken = default)
    {
        var customer = await customers.FindAsync(customerId, cancellationToken);
        if (customer is null)
        {
            return CustomerNotFound<CustomerResponse>();
        }

        var validationErrors = ValidateAndNormalizeInput(input, out var validatedInput);
        if (validationErrors.Count > 0)
        {
            return Rejected<CustomerResponse>("update", validationErrors, customer.Id);
        }

        var orderCount = await customers.CountOrdersAsync(customer.Id, cancellationToken);

        customer.Name = validatedInput.Name;
        customer.Email = validatedInput.Email;
        customer.Phone = validatedInput.Phone;
        customer.Address = validatedInput.Address;

        await PersistChangesAsync("update", customer, cancellationToken);

        logger.LogInformation("Customer {CustomerId} updated.", customer.Id);
        return ServiceResult<CustomerResponse>.Success(ToResponse(customer, orderCount));
    }

    public async Task<ServiceResult> DeleteAsync(
        int customerId,
        CancellationToken cancellationToken = default)
    {
        var customer = await customers.FindAsync(customerId, cancellationToken);
        if (customer is null)
        {
            return ServiceResult.Failure(CustomerNotFoundError());
        }

        if (await customers.HasOrdersAsync(customer.Id, cancellationToken))
        {
            logger.LogWarning(
                "Customer {CustomerId} deletion rejected because order history exists.",
                customer.Id);
            return ServiceResult.Failure(CustomerHasOrdersError());
        }

        customers.Remove(customer);
        var saveError = await TrackedPersistence.TrySaveChangesAsync(
            customers,
            new ExpectedSaveFailures(new Dictionary<PersistenceConstraint, ServiceError>
            {
                [PersistenceConstraint.OrderCustomerReference] = CustomerHasOrdersError()
            }),
            (exception, error) => logger.LogWarning(
                exception,
                "Customer {CustomerId} deletion rejected with error code {ErrorCode}.",
                customerId,
                error.Code),
            exception => logger.LogError(
                exception,
                "Customer persistence operation {Operation} failed for customer {CustomerId}.",
                "delete",
                customerId),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult.Failure(saveError);
        }

        logger.LogInformation("Customer {CustomerId} deleted.", customerId);
        return ServiceResult.Success();
    }

    private async Task PersistChangesAsync(
        string operation,
        Customer customer,
        CancellationToken cancellationToken)
    {
        await TrackedPersistence.SaveChangesAsync(
            customers,
            exception => logger.LogError(
                exception,
                "Customer persistence operation {Operation} failed for customer {CustomerId}.",
                operation,
                customer.Id),
            cancellationToken);
    }

    private static CustomerListCriteria NormalizeQuery(CustomerListRequest? query)
    {
        var searchTerm = string.IsNullOrWhiteSpace(query?.SearchTerm)
            ? null
            : query.SearchTerm.Trim();
        var sortOrder = query is not null && Enum.IsDefined(query.SortOrder)
            ? query.SortOrder
            : CustomerSortOrder.NameAscending;
        var pageRequest = ListPagingPolicy.Normalize(query?.Page, query?.PageSize);

        return new CustomerListCriteria(
            searchTerm,
            sortOrder,
            pageRequest);
    }

    private static IReadOnlyList<ServiceError> ValidateAndNormalizeInput(
        CustomerRequest? input,
        out ValidatedCustomerInput validatedInput)
    {
        validatedInput = ValidatedCustomerInput.Empty;

        if (input is null)
        {
            return
            [
                CreateError(
                    ServiceErrorCategory.Validation,
                    CustomerServiceErrorCodes.InputRequired,
                    "Müşteri bilgileri zorunludur.")
            ];
        }

        var errors = new List<ServiceError>();
        var name = input.Name?.Trim() ?? string.Empty;

        if (name.Length == 0)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                CustomerServiceErrorCodes.NameRequired,
                "Müşteri adı zorunludur.",
                nameof(CustomerRequest.Name)));
        }
        else if (name.Length > MaximumNameLength)
        {
            errors.Add(CreateError(
                ServiceErrorCategory.Validation,
                CustomerServiceErrorCodes.NameTooLong,
                $"Müşteri adı en fazla {MaximumNameLength} karakter olabilir.",
                nameof(CustomerRequest.Name)));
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
        validatedInput = new ValidatedCustomerInput(
            name,
            contact.Email,
            contact.Phone,
            contact.Address);

        return [];
    }

    private ServiceResult<T> Rejected<T>(
        string operation,
        IReadOnlyList<ServiceError> errors,
        int customerId = 0)
    {
        foreach (var error in errors)
        {
            logger.LogWarning(
                "Customer operation {Operation} rejected with error code {ErrorCode} for customer {CustomerId}.",
                operation,
                error.Code,
                customerId);
        }

        return ServiceResult<T>.Failure(errors);
    }

    private static CustomerResponse ToResponse(Customer customer, int orderCount)
    {
        return new CustomerResponse(
            customer.Id,
            customer.Name,
            customer.Email,
            customer.Phone,
            customer.Address,
            orderCount);
    }

    private static ServiceError CustomerHasOrdersError()
    {
        return CreateError(
            ServiceErrorCategory.BusinessRule,
            CustomerServiceErrorCodes.CustomerHasOrders,
            "Sipariş geçmişi bulunan müşteri fiziksel olarak silinemez.");
    }

    private static ServiceResult<T> CustomerNotFound<T>()
    {
        return ServiceResult<T>.Failure(CustomerNotFoundError());
    }

    private static ServiceError CustomerNotFoundError()
    {
        return CreateError(
            ServiceErrorCategory.NotFound,
            CustomerServiceErrorCodes.CustomerNotFound,
            "Müşteri bulunamadı.");
    }

    private static ServiceError CreateError(
        ServiceErrorCategory category,
        string code,
        string message,
        string? field = null)
    {
        return new ServiceError(category, code, message, field);
    }

    private sealed record ValidatedCustomerInput(
        string Name,
        string? Email,
        string? Phone,
        string? Address)
    {
        public static ValidatedCustomerInput Empty { get; } = new(string.Empty, null, null, null);
    }
}
