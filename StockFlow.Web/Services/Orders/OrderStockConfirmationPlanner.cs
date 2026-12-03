using StockFlow.Domain.Entities;

namespace StockFlow.Web.Services.Orders;

/// <summary>
/// Sale ve Purchase onayı için yeni stok miktarlarını entity değiştirmeden hesaplayan bağımlılıksız karar bileşenidir.
/// </summary>
internal sealed class OrderStockConfirmationPlanner
{
    /// <summary>
    /// Durum taşımayan ve dış bağımlılığı bulunmayan bir stok planlayıcısı oluşturur.
    /// </summary>
    public OrderStockConfirmationPlanner()
    {
    }

    /// <summary>
    /// Sale için tüm satırlarda yeterlilik, Purchase için taşma kontrolü yaparak SaleOut veya PurchaseIn planı üretir. Bütün satırları değerlendirir; ihlal varsa her ihlalli satırın hata kodunu, ürün ve miktar bağlamını satır sırasıyla taşıyan ret kararı döndürür.
    /// </summary>
    public OrderStockConfirmationDecision CreatePlan(
        OrderType orderType,
        IReadOnlyCollection<OrderStockConfirmationItem> items)
    {
        return orderType switch
        {
            OrderType.Sale => CreateSalePlan(items),
            OrderType.Purchase => CreatePurchasePlan(items),
            _ => throw new ArgumentOutOfRangeException(nameof(orderType), orderType, null)
        };
    }

    private static OrderStockConfirmationDecision CreateSalePlan(
        IReadOnlyCollection<OrderStockConfirmationItem> items)
    {
        var newStockQuantities = new Dictionary<int, int>(items.Count);

        var failures = new List<OrderStockConfirmationFailure>();

        foreach (var item in items)
        {
            if (item.AvailableQuantity < item.RequestedQuantity)
            {
                failures.Add(ToFailure(OrderServiceErrorCodes.InsufficientStock, item));
                continue;
            }

            newStockQuantities[item.ProductId] =
                item.AvailableQuantity - item.RequestedQuantity;
        }

        return Decide(StockMovementType.SaleOut, newStockQuantities, failures);
    }

    private static OrderStockConfirmationDecision CreatePurchasePlan(
        IReadOnlyCollection<OrderStockConfirmationItem> items)
    {
        var newStockQuantities = new Dictionary<int, int>(items.Count);

        var failures = new List<OrderStockConfirmationFailure>();

        foreach (var item in items)
        {
            try
            {
                newStockQuantities[item.ProductId] = checked(
                    item.AvailableQuantity + item.RequestedQuantity);
            }
            catch (OverflowException)
            {
                failures.Add(ToFailure(OrderServiceErrorCodes.StockQuantityOutOfRange, item));
            }
        }

        return Decide(StockMovementType.PurchaseIn, newStockQuantities, failures);
    }

    private static OrderStockConfirmationDecision Decide(
        StockMovementType movementType,
        IReadOnlyDictionary<int, int> newStockQuantities,
        IReadOnlyList<OrderStockConfirmationFailure> failures)
    {
        return failures.Count > 0
            ? OrderStockConfirmationDecision.Rejected(failures)
            : OrderStockConfirmationDecision.Approved(
                new OrderStockConfirmationPlan(movementType, newStockQuantities));
    }

    private static OrderStockConfirmationFailure ToFailure(
        string errorCode,
        OrderStockConfirmationItem item)
    {
        return new OrderStockConfirmationFailure(
            errorCode,
            item.ProductId,
            item.ProductName,
            item.Sku,
            item.RequestedQuantity,
            item.AvailableQuantity);
    }
}

/// <summary>
/// Planner'a verilen ürün kimliği, adı, SKU'su ile istenen ve mevcut stok miktarlarının değişmez görünümüdür.
/// </summary>
internal readonly record struct OrderStockConfirmationItem(
    int ProductId,
    string ProductName,
    string Sku,
    int RequestedQuantity,
    int AvailableQuantity);

/// <summary>
/// Bütün satırlar doğrulandıktan sonra uygulanabilecek hareket yönünü ve ürün bazlı yeni stokları taşır.
/// </summary>
internal sealed record OrderStockConfirmationPlan(
    StockMovementType MovementType,
    IReadOnlyDictionary<int, int> NewStockQuantities);

/// <summary>
/// Planlanamayan tek bir satırın kararlı hata kodunu ve ürün/miktar bağlamını taşır.
/// </summary>
internal sealed record OrderStockConfirmationFailure(
    string ErrorCode,
    int ProductId,
    string ProductName,
    string Sku,
    int RequestedQuantity,
    int AvailableQuantity);

/// <summary>
/// Stok planlama sonucunu yalnızca onaylanmış plan veya ret ayrıntılarından biri bulunacak şekilde kapsüller.
/// </summary>
internal sealed class OrderStockConfirmationDecision
{
    private OrderStockConfirmationDecision(
        OrderStockConfirmationPlan? plan,
        IReadOnlyList<OrderStockConfirmationFailure> failures)
    {
        Plan = plan;
        Failures = failures;
    }

    public bool IsApproved => Plan is not null;

    public OrderStockConfirmationPlan? Plan { get; }

    public IReadOnlyList<OrderStockConfirmationFailure> Failures { get; }

    /// <summary>
    /// Tüm satır kontrollerini geçen uygulanabilir stok planı için onay kararı oluşturur.
    /// </summary>
    public static OrderStockConfirmationDecision Approved(OrderStockConfirmationPlan plan)
    {
        return new OrderStockConfirmationDecision(plan, []);
    }

    /// <summary>
    /// Kuralı ihlal eden bütün satırlarla ret kararı oluşturur; uygulanabilir plan döndürmez.
    /// </summary>
    public static OrderStockConfirmationDecision Rejected(
        IReadOnlyList<OrderStockConfirmationFailure> failures)
    {
        return new OrderStockConfirmationDecision(null, failures);
    }
}
