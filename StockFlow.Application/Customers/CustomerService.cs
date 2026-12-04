using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Parties;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Customers;

/// <summary>
/// Customer sorgularını yönetir; yazma akışı <see cref="PartyService{TParty, TResponse}"/> ile ortaktır, Customer
/// kuralları, hataları ve port çağrıları buradadır.
/// </summary>
internal sealed class CustomerService(
    ICustomerRepository customers,
    ICustomerQueries customerQueries,
    ILogger<CustomerService> logger)
    : PartyService<Customer, CustomerResponse>(Definition, logger), ICustomerService
{
    private static readonly PartyDefinition Definition = new(
        PartyType: nameof(Customer),
        IdLogProperty: "CustomerId",
        NameRule: new PartyNameRule(
            nameof(CustomerRequest.Name),
            Customer.MaximumNameLength,
            CustomerServiceErrorCodes.NameRequired,
            "Müşteri adı zorunludur.",
            CustomerServiceErrorCodes.NameTooLong,
            $"Müşteri adı en fazla {Customer.MaximumNameLength} karakter olabilir."),
        ContactErrorCodes: new ContactInformationErrorCodes(
            CustomerServiceErrorCodes.EmailTooLong,
            CustomerServiceErrorCodes.EmailInvalid,
            CustomerServiceErrorCodes.PhoneTooLong,
            CustomerServiceErrorCodes.PhoneInvalid,
            CustomerServiceErrorCodes.AddressTooLong),
        InputRequired: new ServiceError(
            ServiceErrorCategory.Validation,
            CustomerServiceErrorCodes.InputRequired,
            "Müşteri bilgileri zorunludur."),
        NotFound: new ServiceError(
            ServiceErrorCategory.NotFound,
            CustomerServiceErrorCodes.CustomerNotFound,
            "Müşteri bulunamadı."),
        HasOrders: new ServiceError(
            ServiceErrorCategory.BusinessRule,
            CustomerServiceErrorCodes.CustomerHasOrders,
            "Sipariş geçmişi bulunan müşteri fiziksel olarak silinemez."),
        OrderReference: PersistenceConstraint.OrderCustomerReference);

    protected override ITrackedChanges Changes => customers;

    public async Task<CustomerListResponse> GetListAsync(
        CustomerListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await customerQueries.ListAsync(criteria, cancellationToken);

        return new CustomerListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages);
    }

    public async Task<ServiceResult<CustomerResponse>> GetByIdAsync(
        int customerId,
        CancellationToken cancellationToken = default)
    {
        var customer = await customerQueries.FindAsync(customerId, cancellationToken);

        return customer is null
            ? ServiceResult<CustomerResponse>.Failure(Definition.NotFound)
            : ServiceResult<CustomerResponse>.Success(customer);
    }

    public Task<ServiceResult<CustomerResponse>> CreateAsync(
        CustomerRequest? input,
        CancellationToken cancellationToken = default)
    {
        return CreatePartyAsync(ToPartyInput(input), cancellationToken);
    }

    public Task<ServiceResult<CustomerResponse>> UpdateAsync(
        int customerId,
        CustomerRequest? input,
        CancellationToken cancellationToken = default)
    {
        return UpdatePartyAsync(customerId, ToPartyInput(input), cancellationToken);
    }

    protected override Task<Customer?> FindTrackedAsync(int partyId, CancellationToken cancellationToken)
    {
        return customers.FindAsync(partyId, cancellationToken);
    }

    protected override Task<int> CountOrdersAsync(int partyId, CancellationToken cancellationToken)
    {
        return customers.CountOrdersAsync(partyId, cancellationToken);
    }

    protected override Task<bool> HasOrdersAsync(int partyId, CancellationToken cancellationToken)
    {
        return customers.HasOrdersAsync(partyId, cancellationToken);
    }

    protected override void Add(Customer party)
    {
        customers.Add(party);
    }

    protected override void Remove(Customer party)
    {
        customers.Remove(party);
    }

    protected override int IdOf(Customer party)
    {
        return party.Id;
    }

    protected override Customer CreateEntity(PartyInput input)
    {
        return Customer.Create(input.Name!, input.Email, input.Phone, input.Address);
    }

    protected override void UpdateEntity(Customer party, PartyInput input)
    {
        party.Update(input.Name!, input.Email, input.Phone, input.Address);
    }

    protected override CustomerResponse ToResponse(Customer party, int orderCount)
    {
        return new CustomerResponse(
            party.Id,
            party.Name,
            party.Email,
            party.Phone,
            party.Address,
            orderCount);
    }

    private static PartyInput? ToPartyInput(CustomerRequest? input)
    {
        return input is null
            ? null
            : new PartyInput(input.Name, input.Email, input.Phone, input.Address);
    }

    private static CustomerListCriteria NormalizeQuery(CustomerListRequest? query)
    {
        return new CustomerListCriteria(
            ListQueryPolicy.NormalizeSearchTerm(query?.SearchTerm),
            ListQueryPolicy.NormalizeSortOrder(query?.SortOrder, CustomerSortOrder.NameAscending),
            ListPagingPolicy.Normalize(query?.Page, query?.PageSize));
    }
}
