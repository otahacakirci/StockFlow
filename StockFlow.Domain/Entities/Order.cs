namespace StockFlow.Domain.Entities;

/// <summary>
/// Satış veya satın alma siparişi aggregate'i. Yalnız <c>Draft → Confirmed</c> ve <c>Draft → Cancelled</c> geçişleri
/// vardır; terminal siparişte her mutasyon <see cref="DomainRule.OrderNotDraft"/> ile reddedilir (BR-STATE-01/02).
/// Kalem birim fiyatı ürün fiyatının sunucu snapshot'ıdır ve mevcut Draft kaleminde korunur; toplam her yazımda
/// kalemlerden yeniden hesaplanır (FR-ORD-05/06). Onay, stokları ve hareketleri tek adımda ya hep ya hiç uygular.
/// Değiştiren metotların reddedeceği kurallar, hiçbir şeyi değiştirmeyen <c>Find*Violation(s)</c> sorgularıyla aynı
/// koddan önceden okunabilir; Service tipli ön kontrollerini bu sorgulardan alır (DEC-018).
/// </summary>
public class Order
{
    public const int MaximumOrderNumberLength = 32;
    public const int MaximumCreatedByUserIdLength = 450;

    private readonly List<OrderItem> items = [];
    private readonly List<StockMovement> stockMovements = [];

    private Order()
    {
    }

    public int Id { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;

    public OrderType Type { get; private set; }

    public OrderStatus Status { get; private set; }

    public DateTime OrderDate { get; private set; }

    public decimal TotalAmount { get; private set; }

    public int? CustomerId { get; private set; }

    public Customer? Customer { get; private set; }

    public int? SupplierId { get; private set; }

    public Supplier? Supplier { get; private set; }

    /// <summary>Oluşturan kullanıcının Identity kimliği; Domain kullanıcı tipini bilmez (DEC-007).</summary>
    public string? CreatedByUserId { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<OrderItem> Items => items;

    public IReadOnlyCollection<StockMovement> StockMovements => stockMovements;

    private StockMovementType ConfirmationMovementType =>
        Type == OrderType.Sale ? StockMovementType.SaleOut : StockMovementType.PurchaseIn;

    /// <summary>
    /// Taraf, sipariş numarası ve en az bir kalemle Draft oluşturur. Her kalemin birim fiyatı ürünün güncel fiyatıdır;
    /// aynı ürün birden fazla kalemde yer alamaz. Stok değiştirmez.
    /// </summary>
    public static Order CreateDraft(
        OrderParty party,
        string orderNumber,
        DateTime orderDateUtc,
        string? createdByUserId,
        IEnumerable<OrderLine> lines)
    {
        ArgumentNullException.ThrowIfNull(party);
        var plannedItems = PlanItemsOrThrow(lines, draft: null, out var totalAmount);

        var order = new Order
        {
            OrderNumber = DomainGuard.RequiredText(orderNumber, MaximumOrderNumberLength, nameof(OrderNumber)),
            Status = OrderStatus.Draft,
            OrderDate = orderDateUtc,
            CreatedByUserId = DomainGuard.OptionalText(
                createdByUserId,
                MaximumCreatedByUserIdLength,
                nameof(CreatedByUserId))
        };

        order.TotalAmount = totalAmount;
        order.ApplyParty(party);
        foreach (var plannedItem in plannedItems)
        {
            order.items.Add(OrderItem.Create(order, plannedItem.Line.Product, plannedItem.Line.Quantity, plannedItem.UnitPrice));
        }

        return order;
    }

    /// <summary>
    /// <see cref="CreateDraft"/>'ın bu satırları reddedeceği ilk kuralı (kalem yok, yinelenen ürün, miktar, birim fiyat,
    /// toplam üst sınırı) hiçbir şey oluşturmadan döndürür; satırlar geçerliyse <c>null</c>.
    /// </summary>
    public static DomainRule? FindDraftViolation(IEnumerable<OrderLine> lines)
    {
        return PlanItems(lines, draft: null, out _, out _)?.Rule;
    }

    /// <summary>Draft siparişin tarafını (ve dolayısıyla türünü) değiştirir.</summary>
    public void ChangeParty(OrderParty party)
    {
        ArgumentNullException.ThrowIfNull(party);
        EnsureDraft();
        ApplyParty(party);
    }

    /// <summary>
    /// Draft kalemlerini istenen satırlarla eşitler: korunan ürünlerde miktar güncellenir ve birim fiyat snapshot'ı
    /// korunur, yeni ürünlerde güncel fiyat alınır, istenmeyen kalemler çıkarılır ve döndürülür. Toplam yeniden
    /// hesaplanır; ihlalde hiçbir kalem değişmez.
    /// </summary>
    public IReadOnlyList<OrderItem> ReplaceItems(IEnumerable<OrderLine> lines)
    {
        EnsureDraft();
        var plannedItems = PlanItemsOrThrow(lines, this, out var totalAmount);

        var retainedItems = plannedItems
            .Where(plannedItem => plannedItem.ExistingItem is not null)
            .Select(plannedItem => plannedItem.ExistingItem!)
            .ToHashSet();
        var removedItems = items.Where(item => !retainedItems.Contains(item)).ToList();

        foreach (var removedItem in removedItems)
        {
            items.Remove(removedItem);
        }

        foreach (var plannedItem in plannedItems)
        {
            if (plannedItem.ExistingItem is { } existingItem)
            {
                existingItem.ChangeQuantity(plannedItem.Line.Quantity);
            }
            else
            {
                items.Add(OrderItem.Create(this, plannedItem.Line.Product, plannedItem.Line.Quantity, plannedItem.UnitPrice));
            }
        }

        TotalAmount = totalAmount;
        return removedItems;
    }

    /// <summary>
    /// <see cref="ReplaceItems"/>'ın bu satırları reddedeceği ilk kuralı hiçbir kalemi değiştirmeden döndürür; korunan
    /// kalemlerin birim fiyat snapshot'ını hesaba katar. Sipariş Draft değilse <see cref="DomainRule.OrderNotDraft"/>,
    /// satırlar geçerliyse <c>null</c>.
    /// </summary>
    public DomainRule? FindReplaceItemsViolation(IEnumerable<OrderLine> lines)
    {
        return (DraftViolation() ?? PlanItems(lines, this, out _, out _))?.Rule;
    }

    /// <summary>
    /// Onayın her kalemde uygulayacağı stok hareketini hiçbir şeyi değiştirmeden denetler ve uygulanamayan kalemleri
    /// kalem sırasıyla döndürür: Sale'de yetersiz stok (<see cref="DomainRule.ProductStockInsufficient"/>), Purchase'ta
    /// stok aralığı taşması (<see cref="DomainRule.ProductStockOutOfRange"/>). Kalem ürünleri yüklü olmalıdır. Boş liste
    /// onayın stok açısından uygulanabilir olduğunu gösterir; <see cref="Confirm"/> aynı denetimi kullanır (FR-STOCK-04).
    /// </summary>
    public IReadOnlyList<OrderStockViolation> FindConfirmationStockViolations()
    {
        EnsureItemProductsLoaded();
        var movementType = ConfirmationMovementType;
        var rule = movementType.IsInbound() ? DomainRule.ProductStockOutOfRange : DomainRule.ProductStockInsufficient;

        return items
            .OrderBy(item => item.Id)
            .Where(item => !item.Product.CanAdjustStock(movementType, item.Quantity))
            .Select(item => new OrderStockViolation(item, rule))
            .ToList();
    }

    /// <summary>
    /// Draft siparişi onaylar: kalem ürünleri yüklü olmalıdır. Önce bütün kalemlerin stok etkisi doğrulanır; biri bile
    /// uygulanamıyorsa hiçbir ürün, hareket veya durum değişmez. Ardından her kalem için stok
    /// <see cref="StockMovementType.PurchaseIn"/> / <see cref="StockMovementType.SaleOut"/> hareketiyle değişir, toplam
    /// yeniden hesaplanır ve durum Confirmed olur (BR-ATOM-01…04).
    /// </summary>
    public void Confirm(DateTime confirmedAtUtc)
    {
        EnsureDraft();
        EnsurePartyMatchesType();

        if (items.Count == 0)
        {
            throw new DomainRuleViolationException(
                DomainRule.OrderItemsRequired,
                "Kalemi bulunmayan sipariş onaylanamaz.");
        }

        if (FindConfirmationStockViolations() is [var firstViolation, ..])
        {
            throw firstViolation.Rule == DomainRule.ProductStockOutOfRange
                ? new DomainRuleViolationException(
                    DomainRule.ProductStockOutOfRange,
                    "Onay, en az bir ürünün stok miktarını desteklenen aralığın dışına çıkarıyor.")
                : new DomainRuleViolationException(
                    DomainRule.ProductStockInsufficient,
                    "Onay için en az bir kalemde yeterli stok bulunmuyor.");
        }

        var currentItems = items
            .Select(item => new PlannedItem(new OrderLine(item.Product, item.Quantity), item, item.UnitPrice))
            .ToList();
        if (CalculateTotal(currentItems, out var totalAmount) is { } totalViolation)
        {
            throw totalViolation;
        }

        var movementType = ConfirmationMovementType;
        var description = BuildMovementDescription(movementType);
        foreach (var item in items)
        {
            item.Product.AdjustStock(movementType, item.Quantity, confirmedAtUtc, description, this);
        }

        TotalAmount = totalAmount;
        Status = OrderStatus.Confirmed;
    }

    /// <summary>Draft siparişi stok veya hareket üretmeden terminal Cancelled durumuna geçirir.</summary>
    public void Cancel()
    {
        EnsureDraft();
        Status = OrderStatus.Cancelled;
    }

    /// <summary>Yalnız Draft siparişin fiziksel olarak silinebileceğini doğrular (DESIGN §6.3).</summary>
    public void EnsureDeletable()
    {
        EnsureDraft();
    }

    internal void AttachStockMovement(StockMovement movement)
    {
        stockMovements.Add(movement);
    }

    private DomainRuleViolationException? DraftViolation()
    {
        return Status == OrderStatus.Draft
            ? null
            : new DomainRuleViolationException(
                DomainRule.OrderNotDraft,
                $"Bu işlem yalnız taslak siparişte yapılabilir; sipariş durumu {Status}.");
    }

    private void EnsureDraft()
    {
        if (DraftViolation() is { } violation)
        {
            throw violation;
        }
    }

    private void EnsureItemProductsLoaded()
    {
        if (items.Any(item => item.Product is null || item.Product.Id != item.ProductId))
        {
            throw new DomainRuleViolationException(
                DomainRule.OrderItemProductMissing,
                "Stok denetimi ve onay için bütün kalem ürünleri yüklenmiş olmalıdır.");
        }
    }

    private OrderItem? FindItem(Product product)
    {
        return items.FirstOrDefault(item => product.Id > 0
            ? item.ProductId == product.Id
            : ReferenceEquals(item.Product, product));
    }

    private void EnsurePartyMatchesType()
    {
        var matches = Type switch
        {
            OrderType.Sale => (CustomerId is > 0 || Customer is not null) && SupplierId is null && Supplier is null,
            OrderType.Purchase => (SupplierId is > 0 || Supplier is not null) && CustomerId is null && Customer is null,
            _ => false
        };

        if (!matches)
        {
            throw new DomainRuleViolationException(
                DomainRule.OrderPartyInvalid,
                "Sipariş türü ile taraf bilgisi uyumlu değil.");
        }
    }

    private void ApplyParty(OrderParty party)
    {
        Type = party.Type;
        if (party.Type == OrderType.Sale)
        {
            Customer = party.Customer;
            CustomerId = party.Customer!.Id > 0 ? party.Customer.Id : null;
            Supplier = null;
            SupplierId = null;
        }
        else
        {
            Supplier = party.Supplier;
            SupplierId = party.Supplier!.Id > 0 ? party.Supplier.Id : null;
            Customer = null;
            CustomerId = null;
        }
    }

    private string BuildMovementDescription(StockMovementType movementType)
    {
        var movementName = movementType == StockMovementType.PurchaseIn
            ? "satın alma stok girişi"
            : "satış stok çıkışı";

        return $"Sipariş {OrderNumber}: {movementName}.";
    }

    private static List<PlannedItem> PlanItemsOrThrow(
        IEnumerable<OrderLine> lines,
        Order? draft,
        out decimal totalAmount)
    {
        return PlanItems(lines, draft, out var plannedItems, out totalAmount) is { } violation
            ? throw violation
            : plannedItems;
    }

    // Satırları doğrular, kalem planını ve toplamı hesaplar; hiçbir kalemi değiştirmez. İhlali fırlatmadan döndürür:
    // değiştiren metotlar onu fırlatır, Find*Violation sorguları yalnız kuralını okur (tek kaynak). Draft verilirse
    // korunan kalemler snapshot'ı, yeni ürünler güncel fiyatı kullanır. Kayıtlı ürünler kimlikle, henüz kaydedilmemiş
    // ürünler (ör. demo seed) nesne kimliğiyle karşılaştırılır.
    private static DomainRuleViolationException? PlanItems(
        IEnumerable<OrderLine> lines,
        Order? draft,
        out List<PlannedItem> plannedItems,
        out decimal totalAmount)
    {
        ArgumentNullException.ThrowIfNull(lines);
        plannedItems = [];
        totalAmount = 0;

        var requestedLines = lines.ToList();
        if (requestedLines.Count == 0)
        {
            return new DomainRuleViolationException(
                DomainRule.OrderItemsRequired,
                "Sipariş en az bir kalem içermelidir.");
        }

        var persistedProductIds = new HashSet<int>();
        var transientProducts = new HashSet<Product>(ReferenceEqualityComparer.Instance);
        foreach (var line in requestedLines)
        {
            if (line.Product is null)
            {
                throw new ArgumentException("Sipariş kaleminin ürünü belirtilmelidir.", nameof(lines));
            }

            if (OrderItem.FindQuantityViolation(line.Quantity) is { } quantityViolation)
            {
                return quantityViolation;
            }

            var isUnique = line.Product.Id > 0
                ? persistedProductIds.Add(line.Product.Id)
                : transientProducts.Add(line.Product);
            if (!isUnique)
            {
                return new DomainRuleViolationException(
                    DomainRule.OrderDuplicateProduct,
                    "Aynı ürün siparişte birden fazla kalem olarak yer alamaz.");
            }

            var existingItem = draft?.FindItem(line.Product);
            plannedItems.Add(new PlannedItem(line, existingItem, existingItem?.UnitPrice ?? line.Product.Price));
        }

        return CalculateTotal(plannedItems, out totalAmount);
    }

    // Birim fiyatları ve toplam sınırını doğrular; ihlali fırlatmadan döndürür.
    private static DomainRuleViolationException? CalculateTotal(
        IReadOnlyList<PlannedItem> plannedItems,
        out decimal totalAmount)
    {
        totalAmount = 0;

        try
        {
            foreach (var plannedItem in plannedItems)
            {
                if (!MonetaryAmount.IsValidPositive(plannedItem.UnitPrice))
                {
                    return new DomainRuleViolationException(
                        DomainRule.OrderItemPriceInvalid,
                        "Sipariş kaleminin birim fiyatı pozitif ve saklanabilir aralıkta olmalıdır.");
                }

                totalAmount = checked(totalAmount + (plannedItem.UnitPrice * plannedItem.Line.Quantity));
            }
        }
        catch (OverflowException)
        {
            return TotalOutOfRange();
        }

        return totalAmount > MonetaryAmount.Maximum ? TotalOutOfRange() : null;
    }

    private static DomainRuleViolationException TotalOutOfRange()
    {
        return new DomainRuleViolationException(
            DomainRule.OrderTotalOutOfRange,
            "Sipariş toplamı desteklenen tutar aralığını aşıyor.");
    }

    private sealed record PlannedItem(OrderLine Line, OrderItem? ExistingItem, decimal UnitPrice);
}
