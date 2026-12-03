namespace StockFlow.Application.Categories;

/// <summary>
/// Kategori oluşturma ve güncelleme girdisi.
/// </summary>
public sealed record CategoryRequest
{
    public string Name { get; init; } = string.Empty;
}
