namespace StockFlow.Application.Customers;

/// <summary>
/// Müşteri listesinin arama, sıralama ve sayfalama isteği.
/// </summary>
public sealed record CustomerListRequest
{
    public string? SearchTerm { get; init; }

    public CustomerSortOrder SortOrder { get; init; } = CustomerSortOrder.NameAscending;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
