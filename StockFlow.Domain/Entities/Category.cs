namespace StockFlow.Domain.Entities;

/// <summary>Ürün kategorisi; ad kırpılmış, zorunlu ve en fazla <see cref="MaximumNameLength"/> karakterdir.</summary>
public class Category
{
    public const int MaximumNameLength = 100;

    private readonly List<Product> products = [];

    private Category()
    {
    }

    public int Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public IReadOnlyCollection<Product> Products => products;

    public static Category Create(string name)
    {
        var category = new Category();
        category.Rename(name);
        return category;
    }

    public void Rename(string name)
    {
        Name = DomainGuard.RequiredText(name, MaximumNameLength, nameof(Name));
    }
}
