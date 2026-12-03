namespace StockFlow.Application.Customers;

/// <summary>
/// Açılır liste için müşteri seçeneği.
/// </summary>
public sealed record CustomerSelectionOptionResponse(
    int Id,
    string Name);
