namespace StockFlow.Application.Customers;

/// <summary>
/// Sipariş sayısıyla müşteri çıktısı.
/// </summary>
public sealed record CustomerResponse(
    int Id,
    string Name,
    string? Email,
    string? Phone,
    string? Address,
    int OrderCount);
