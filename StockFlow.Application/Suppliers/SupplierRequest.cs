namespace StockFlow.Application.Suppliers;

/// <summary>
/// Tedarikçi oluşturma ve güncelleme girdisi.
/// </summary>
public sealed record SupplierRequest
{
    public string CompanyName { get; init; } = string.Empty;

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public string? Address { get; init; }
}
