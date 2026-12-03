namespace StockFlow.Application.Suppliers;

/// <summary>
/// Sipariş sayısıyla tedarikçi çıktısı.
/// </summary>
public sealed record SupplierResponse(
    int Id,
    string CompanyName,
    string? Email,
    string? Phone,
    string? Address,
    int OrderCount);
