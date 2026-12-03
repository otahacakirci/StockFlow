namespace StockFlow.Application.Suppliers;

/// <summary>
/// Tedarikçi listesinin arama, sıralama ve sayfalama isteği.
/// </summary>
public sealed record SupplierListRequest
{
    public string? SearchTerm { get; init; }

    public SupplierSortOrder SortOrder { get; init; } = SupplierSortOrder.CompanyNameAscending;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
