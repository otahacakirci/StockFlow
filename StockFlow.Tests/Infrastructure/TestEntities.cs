using StockFlow.Domain.Entities;

namespace StockFlow.Tests.Infrastructure;

/// <summary>
/// Test fixture'larını Domain factory'leri ve davranış metotlarıyla kuran kısa yardımcılar (DEC-018). Entity'ler
/// <c>private set</c> taşıdığı için fixture'lar uygulamanın üretebileceği geçerli durumlardan oluşur: Confirmed
/// sipariş stokları ve hareketleri <see cref="Order.Confirm"/> ile, açılış stoğu <see cref="Product.Create(string, string, decimal, int, Category, int, DateTime)"/>
/// ile yazılır. Domain'in bilinçli olarak reddettiği satırları deneyen şema testleri ham SQL kullanır.
/// </summary>
internal static class TestEntities
{
    public static readonly DateTime DefaultDateUtc = new(2026, 8, 1, 12, 0, 0, DateTimeKind.Utc);

    public static Category NewCategory(string name = "Test Kategori")
    {
        return Category.Create(name);
    }

    public static Product NewProduct(
        Category category,
        string? name = null,
        string? sku = null,
        decimal price = 10m,
        int stockQuantity = 0,
        int minimumStockQuantity = 0,
        DateTime? openingBalanceDateUtc = null)
    {
        return Product.Create(
            name ?? "Test Ürün",
            sku ?? UniqueSku(),
            price,
            minimumStockQuantity,
            category,
            stockQuantity,
            openingBalanceDateUtc ?? DefaultDateUtc);
    }

    public static Product NewProduct(
        int categoryId,
        string? name = null,
        string? sku = null,
        decimal price = 10m,
        int stockQuantity = 0,
        int minimumStockQuantity = 0,
        DateTime? openingBalanceDateUtc = null)
    {
        return Product.Create(
            name ?? "Test Ürün",
            sku ?? UniqueSku(),
            price,
            minimumStockQuantity,
            categoryId,
            stockQuantity,
            openingBalanceDateUtc ?? DefaultDateUtc);
    }

    public static Customer NewCustomer(
        string name = "Test Müşteri",
        string? email = null,
        string? phone = null,
        string? address = null)
    {
        return Customer.Create(name, email, phone, address);
    }

    public static Supplier NewSupplier(
        string companyName = "Test Tedarikçi",
        string? email = null,
        string? phone = null,
        string? address = null)
    {
        return Supplier.Create(companyName, email, phone, address);
    }

    public static Order NewSaleDraft(
        Customer customer,
        params (Product Product, int Quantity)[] lines)
    {
        return NewDraft(OrderParty.Sale(customer), DefaultDateUtc, lines);
    }

    public static Order NewPurchaseDraft(
        Supplier supplier,
        params (Product Product, int Quantity)[] lines)
    {
        return NewDraft(OrderParty.Purchase(supplier), DefaultDateUtc, lines);
    }

    public static Order NewDraft(
        OrderParty party,
        DateTime orderDateUtc,
        params (Product Product, int Quantity)[] lines)
    {
        return NewDraft(party, orderDateUtc, UniqueOrderNumber(), createdByUserId: null, lines);
    }

    public static Order NewDraft(
        OrderParty party,
        DateTime orderDateUtc,
        string orderNumber,
        string? createdByUserId,
        params (Product Product, int Quantity)[] lines)
    {
        return Order.CreateDraft(
            party,
            orderNumber,
            orderDateUtc,
            createdByUserId,
            lines.Select(line => new OrderLine(line.Product, line.Quantity)));
    }

    /// <summary>Taslağı verilen anda onaylar ve aynı nesneyi döndürür; stok ve hareketler Domain'de uygulanır.</summary>
    public static Order Confirmed(this Order order, DateTime? confirmedAtUtc = null)
    {
        order.Confirm(confirmedAtUtc ?? order.OrderDate);
        return order;
    }

    /// <summary>Taslağı istenen duruma Domain geçişiyle taşır; Draft için aynı nesneyi değiştirmeden döndürür.</summary>
    public static Order WithStatus(this Order order, OrderStatus status, DateTime? confirmedAtUtc = null)
    {
        return status switch
        {
            OrderStatus.Draft => order,
            OrderStatus.Confirmed => order.Confirmed(confirmedAtUtc),
            OrderStatus.Cancelled => order.Cancelled(),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };
    }

    /// <summary>Taslağı iptal eder ve aynı nesneyi döndürür.</summary>
    public static Order Cancelled(this Order order)
    {
        order.Cancel();
        return order;
    }

    /// <summary>
    /// Taslağı, kalemlerin birim fiyat snapshot'ı verilen değer olacak biçimde oluşturur: ürün fiyatı taslak anında
    /// <see cref="Product.UpdateDetails"/> ile snapshot değerine çekilir, ardından eski değerine döndürülür. Bu, taslaktan
    /// sonra ürün fiyatının değiştiği gerçek akışı Domain davranışlarıyla üretir.
    /// </summary>
    public static Order NewDraftWithSnapshots(
        OrderParty party,
        DateTime orderDateUtc,
        string orderNumber,
        params (Product Product, int Quantity, decimal UnitPrice)[] lines)
    {
        var currentPrices = lines
            .Select(line => line.Product)
            .Distinct()
            .ToDictionary(product => product, product => product.Price);
        foreach (var line in lines)
        {
            SetPrice(line.Product, line.UnitPrice);
        }

        var order = NewDraft(
            party,
            orderDateUtc,
            orderNumber,
            createdByUserId: null,
            lines.Select(line => (line.Product, line.Quantity)).ToArray());
        foreach (var (product, price) in currentPrices)
        {
            SetPrice(product, price);
        }

        return order;
    }

    /// <summary>Yalnız fiyatı değiştirir; diğer düzenlenebilir alanlar korunur.</summary>
    public static void SetPrice(Product product, decimal price)
    {
        product.UpdateDetails(product.Name, product.Sku, price, product.MinimumStockQuantity, product.CategoryId);
    }

    public static string UniqueSku(string prefix = "TST")
    {
        return $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 33, Product.MaximumSkuLength)];
    }

    public static string UniqueOrderNumber()
    {
        return $"T-{Guid.NewGuid():N}"[..Order.MaximumOrderNumberLength];
    }
}
