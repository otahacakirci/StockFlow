namespace StockFlow.Application.Suppliers;

/// <summary>
/// Açılır liste için tedarikçi seçeneği.
/// </summary>
public sealed record SupplierSelectionOptionResponse(
    int Id,
    string CompanyName);
