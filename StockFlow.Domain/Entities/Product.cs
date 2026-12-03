namespace StockFlow.Domain.Entities;

/// <summary>
/// Stoklanan ürün. Fiyat pozitif ve saklanabilir aralıktadır; stok ve minimum stok negatif olamaz. Stok yalnız
/// <see cref="AdjustStock"/> ile, eşleşen <see cref="StockMovement"/> kaydıyla birlikte değişir; böylece her ürün için
/// hareket net toplamı stoğa eşit kalır (FR-STOCK-08, DEC-014).
/// </summary>
public class Product
{
    public const int MaximumNameLength = 150;
    public const int MaximumSkuLength = 64;
    public const string OpeningBalanceDescription = "Açılış stoğu.";

    private readonly List<OrderItem> orderItems = [];
    private readonly List<StockMovement> stockMovements = [];

    private Product()
    {
    }

    public int Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Sku { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    public int StockQuantity { get; private set; }

    public int MinimumStockQuantity { get; private set; }

    public int CategoryId { get; private set; }

    public Category Category { get; private set; } = null!;

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<OrderItem> OrderItems => orderItems;

    public IReadOnlyCollection<StockMovement> StockMovements => stockMovements;

    /// <summary>
    /// Kayıtlı bir kategoriye bağlı ürün oluşturur. Açılış stoğu pozitifse siparişsiz <see cref="StockMovementType.OpeningBalance"/>
    /// hareketi ürünle birlikte eklenir; sıfırsa hareket yazılmaz.
    /// </summary>
    public static Product Create(
        string name,
        string sku,
        decimal price,
        int minimumStockQuantity,
        int categoryId,
        int openingStockQuantity,
        DateTime openingBalanceDateUtc)
    {
        EnsureCategoryId(categoryId);
        var product = new Product { CategoryId = categoryId };
        product.Initialize(name, sku, price, minimumStockQuantity, openingStockQuantity, openingBalanceDateUtc);
        return product;
    }

    /// <summary>
    /// Kategori nesnesine bağlı ürün oluşturur; kategori ve ürün aynı kayıtta yazılabilir (ör. demo seed).
    /// </summary>
    public static Product Create(
        string name,
        string sku,
        decimal price,
        int minimumStockQuantity,
        Category category,
        int openingStockQuantity,
        DateTime openingBalanceDateUtc)
    {
        ArgumentNullException.ThrowIfNull(category);
        var product = new Product
        {
            Category = category,
            CategoryId = category.Id
        };
        product.Initialize(name, sku, price, minimumStockQuantity, openingStockQuantity, openingBalanceDateUtc);
        return product;
    }

    /// <summary>Ad, SKU, fiyat, minimum stok ve kategoriyi günceller; stok ve hareket geçmişine dokunmaz.</summary>
    public void UpdateDetails(string name, string sku, decimal price, int minimumStockQuantity, int categoryId)
    {
        EnsureCategoryId(categoryId);
        ApplyDetails(name, sku, price, minimumStockQuantity);
        CategoryId = categoryId;
    }

    /// <summary>Hareketin stoğu negatife düşürmeden ve <see cref="int"/> aralığını aşmadan uygulanıp uygulanamayacağını döndürür.</summary>
    public bool CanAdjustStock(StockMovementType type, int quantity)
    {
        return quantity > 0 && TryCalculateStock(type, quantity, out _);
    }

    /// <summary>
    /// Stoğu hareket türünün yönüne göre değiştirir ve eşleşen hareketi ekleyip döndürür. Sipariş bağı türle uyumlu
    /// olmalıdır (<see cref="StockMovementTypeExtensions.RequiresOrder"/>); yetersiz stok veya taşma hiçbir alanı değiştirmeden reddedilir.
    /// </summary>
    public StockMovement AdjustStock(
        StockMovementType type,
        int quantity,
        DateTime movementDateUtc,
        string description,
        Order? order = null)
    {
        if (quantity <= 0)
        {
            throw new DomainRuleViolationException(
                DomainRule.StockMovementQuantityInvalid,
                "Stok hareketi miktarı sıfırdan büyük olmalıdır.");
        }

        if (type.RequiresOrder() != order is not null)
        {
            throw new DomainRuleViolationException(
                DomainRule.StockMovementOrderMismatch,
                $"{type} hareketinin sipariş bağı hareket türüyle uyumlu değil.");
        }

        if (!TryCalculateStock(type, quantity, out var newStockQuantity))
        {
            throw type.IsInbound()
                ? new DomainRuleViolationException(
                    DomainRule.ProductStockOutOfRange,
                    "Stok hareketi stok miktarını desteklenen aralığın dışına çıkarıyor.")
                : new DomainRuleViolationException(
                    DomainRule.ProductStockInsufficient,
                    "Stok hareketi için yeterli stok bulunmuyor.");
        }

        var movement = StockMovement.Create(this, order, type, quantity, description, movementDateUtc);
        StockQuantity = newStockQuantity;
        stockMovements.Add(movement);
        order?.AttachStockMovement(movement);
        return movement;
    }

    private void Initialize(
        string name,
        string sku,
        decimal price,
        int minimumStockQuantity,
        int openingStockQuantity,
        DateTime openingBalanceDateUtc)
    {
        ApplyDetails(name, sku, price, minimumStockQuantity);

        if (openingStockQuantity < 0)
        {
            throw new DomainRuleViolationException(
                DomainRule.ProductStockOutOfRange,
                "Açılış stok miktarı sıfır veya pozitif olmalıdır.");
        }

        if (openingStockQuantity > 0)
        {
            AdjustStock(
                StockMovementType.OpeningBalance,
                openingStockQuantity,
                openingBalanceDateUtc,
                OpeningBalanceDescription);
        }
    }

    private void ApplyDetails(string name, string sku, decimal price, int minimumStockQuantity)
    {
        var normalizedName = DomainGuard.RequiredText(name, MaximumNameLength, nameof(Name));
        var normalizedSku = DomainGuard.RequiredText(sku, MaximumSkuLength, nameof(Sku));

        if (!MonetaryAmount.IsValidPositive(price))
        {
            throw new DomainRuleViolationException(
                DomainRule.ProductPriceInvalid,
                "Fiyat pozitif, en fazla iki ondalık basamaklı ve desteklenen tutar aralığında olmalıdır.");
        }

        if (minimumStockQuantity < 0)
        {
            throw new DomainRuleViolationException(
                DomainRule.ValueOutOfRange,
                "Minimum stok miktarı sıfır veya pozitif olmalıdır.");
        }

        Name = normalizedName;
        Sku = normalizedSku;
        Price = price;
        MinimumStockQuantity = minimumStockQuantity;
    }

    private bool TryCalculateStock(StockMovementType type, int quantity, out int newStockQuantity)
    {
        var candidate = (long)StockQuantity + type.SignedQuantity(quantity);
        if (candidate is < 0 or > int.MaxValue)
        {
            newStockQuantity = StockQuantity;
            return false;
        }

        newStockQuantity = (int)candidate;
        return true;
    }

    private static void EnsureCategoryId(int categoryId)
    {
        if (categoryId <= 0)
        {
            throw new DomainRuleViolationException(DomainRule.ValueOutOfRange, "Geçerli bir kategori gereklidir.");
        }
    }
}
