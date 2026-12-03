namespace StockFlow.Application.Customers;

/// <summary>
/// Müşteri oluşturma ve güncelleme girdisi.
/// </summary>
public sealed record CustomerRequest
{
    public string Name { get; init; } = string.Empty;

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public string? Address { get; init; }
}
