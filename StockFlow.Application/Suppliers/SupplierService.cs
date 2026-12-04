using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Parties;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Suppliers;

/// <summary>
/// Supplier sorgularını yönetir; yazma akışı <see cref="PartyService{TParty, TResponse}"/> ile ortaktır, Supplier
/// kuralları, hataları ve port çağrıları buradadır.
/// </summary>
internal sealed class SupplierService(
    ISupplierRepository suppliers,
    ISupplierQueries supplierQueries,
    ILogger<SupplierService> logger)
    : PartyService<Supplier, SupplierResponse>(Definition, logger), ISupplierService
{
    private static readonly PartyDefinition Definition = new(
        PartyType: nameof(Supplier),
        IdLogProperty: "SupplierId",
        NameRule: new PartyNameRule(
            nameof(SupplierRequest.CompanyName),
            Supplier.MaximumCompanyNameLength,
            SupplierServiceErrorCodes.CompanyNameRequired,
            "Şirket adı zorunludur.",
            SupplierServiceErrorCodes.CompanyNameTooLong,
            $"Şirket adı en fazla {Supplier.MaximumCompanyNameLength} karakter olabilir."),
        ContactErrorCodes: new ContactInformationErrorCodes(
            SupplierServiceErrorCodes.EmailTooLong,
            SupplierServiceErrorCodes.EmailInvalid,
            SupplierServiceErrorCodes.PhoneTooLong,
            SupplierServiceErrorCodes.PhoneInvalid,
            SupplierServiceErrorCodes.AddressTooLong),
        InputRequired: new ServiceError(
            ServiceErrorCategory.Validation,
            SupplierServiceErrorCodes.InputRequired,
            "Tedarikçi bilgileri zorunludur."),
        NotFound: new ServiceError(
            ServiceErrorCategory.NotFound,
            SupplierServiceErrorCodes.SupplierNotFound,
            "Tedarikçi bulunamadı."),
        HasOrders: new ServiceError(
            ServiceErrorCategory.BusinessRule,
            SupplierServiceErrorCodes.SupplierHasOrders,
            "Sipariş geçmişi bulunan tedarikçi fiziksel olarak silinemez."),
        OrderReference: PersistenceConstraint.OrderSupplierReference);

    protected override ITrackedChanges Changes => suppliers;

    public async Task<SupplierListResponse> GetListAsync(
        SupplierListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await supplierQueries.ListAsync(criteria, cancellationToken);

        return new SupplierListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages);
    }

    public async Task<ServiceResult<SupplierResponse>> GetByIdAsync(
        int supplierId,
        CancellationToken cancellationToken = default)
    {
        var supplier = await supplierQueries.FindAsync(supplierId, cancellationToken);

        return supplier is null
            ? ServiceResult<SupplierResponse>.Failure(Definition.NotFound)
            : ServiceResult<SupplierResponse>.Success(supplier);
    }

    public Task<ServiceResult<SupplierResponse>> CreateAsync(
        SupplierRequest? input,
        CancellationToken cancellationToken = default)
    {
        return CreatePartyAsync(ToPartyInput(input), cancellationToken);
    }

    public Task<ServiceResult<SupplierResponse>> UpdateAsync(
        int supplierId,
        SupplierRequest? input,
        CancellationToken cancellationToken = default)
    {
        return UpdatePartyAsync(supplierId, ToPartyInput(input), cancellationToken);
    }

    protected override Task<Supplier?> FindTrackedAsync(int partyId, CancellationToken cancellationToken)
    {
        return suppliers.FindAsync(partyId, cancellationToken);
    }

    protected override Task<int> CountOrdersAsync(int partyId, CancellationToken cancellationToken)
    {
        return suppliers.CountOrdersAsync(partyId, cancellationToken);
    }

    protected override Task<bool> HasOrdersAsync(int partyId, CancellationToken cancellationToken)
    {
        return suppliers.HasOrdersAsync(partyId, cancellationToken);
    }

    protected override void Add(Supplier party)
    {
        suppliers.Add(party);
    }

    protected override void Remove(Supplier party)
    {
        suppliers.Remove(party);
    }

    protected override int IdOf(Supplier party)
    {
        return party.Id;
    }

    protected override Supplier CreateEntity(PartyInput input)
    {
        return Supplier.Create(input.Name!, input.Email, input.Phone, input.Address);
    }

    protected override void UpdateEntity(Supplier party, PartyInput input)
    {
        party.Update(input.Name!, input.Email, input.Phone, input.Address);
    }

    protected override SupplierResponse ToResponse(Supplier party, int orderCount)
    {
        return new SupplierResponse(
            party.Id,
            party.CompanyName,
            party.Email,
            party.Phone,
            party.Address,
            orderCount);
    }

    private static PartyInput? ToPartyInput(SupplierRequest? input)
    {
        return input is null
            ? null
            : new PartyInput(input.CompanyName, input.Email, input.Phone, input.Address);
    }

    private static SupplierListCriteria NormalizeQuery(SupplierListRequest? query)
    {
        return new SupplierListCriteria(
            ListQueryPolicy.NormalizeSearchTerm(query?.SearchTerm),
            ListQueryPolicy.NormalizeSortOrder(query?.SortOrder, SupplierSortOrder.CompanyNameAscending),
            ListPagingPolicy.Normalize(query?.Page, query?.PageSize));
    }
}
