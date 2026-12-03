namespace StockFlow.Application.Categories;

/// <summary>
/// Açılır liste için kategori seçeneği.
/// </summary>
public sealed record CategorySelectionOptionResponse(
    int Id,
    string Name);
