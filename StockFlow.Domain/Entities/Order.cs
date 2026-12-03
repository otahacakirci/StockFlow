namespace StockFlow.Domain.Entities;

/// <summary>
/// Satış veya satın alma siparişi aggregate'i. Yalnız <c>Draft → Confirmed</c> ve <c>Draft → Cancelled</c> geçişleri
/// vardır; terminal siparişte her mutasyon <see cref="DomainRule.OrderNotDraft"/> ile reddedilir (BR-STATE-01/02).
/// Kalem birim fiyatı ürün fiyatının sunucu snapshot'ıdır ve mevcut Draft kaleminde korunur; toplam her yazımda
/// kalemlerden yeniden hesaplanır (FR-ORD-05/06). Onay, stokları ve hareketleri tek adımda ya hep ya hiç uygular.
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
        var validatedLines = ValidateLines(lines);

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

        var plannedItems = validatedLines
            .Select(line => new PlannedItem(line, ExistingItem: null, line.Product.Price))
            .ToList();
        order.TotalAmount = CalculateTotal(plannedItems);
        order.ApplyParty(party);
        foreach (var plannedItem in plannedItems)
        {
            order.items.Add(OrderItem.Create(order, plannedItem.Line.Product, plannedItem.Line.Quantity, plannedItem.UnitPrice));
        }

        return order;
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
        var validatedLines = ValidateLines(lines);

        var plannedItems = validatedLines
            .Select(line => FindItem(line.Product) is { } existingItem
                ? new PlannedItem(line, existingItem, existingItem.UnitPrice)
                : new PlannedItem(line, ExistingItem: null, line.Product.Price))
            .ToList();
        var totalAmount = CalculateTotal(plannedItems);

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

        if (items.Any(item => item.Product is null || item.Product.Id != item.ProductId))
        {
            throw new DomainRuleViolationException(
                DomainRule.OrderItemProductMissing,
                "Onay için bütün kalem ürünleri yüklenmiş olmalıdır.");
        }

        var movementType = Type == OrderType.Sale ? StockMovementType.SaleOut : StockMovementType.PurchaseIn;
        if (items.Any(item => !item.Product.CanAdjustStock(movementType, item.Quantity)))
        {
            throw movementType.IsInbound()
                ? new DomainRuleViolationException(
                    DomainRule.ProductStockOutOfRange,
                    "Onay, en az bir ürünün stok miktarını desteklenen aralığın dışına çıkarıyor.")
                : new DomainRuleViolationException(
                    DomainRule.ProductStockInsufficient,
                    "Onay için en az bir kalemde yeterli stok bulunmuyor.");
        }

        var totalAmount = CalculateTotal(items
            .Select(item => new PlannedItem(new OrderLine(item.Product, item.Quantity), item, item.UnitPrice))
            .ToList());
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

    private void EnsureDraft()
    {
        if (Status != OrderStatus.Draft)
        {
            throw new DomainRuleViolationException(
                DomainRule.OrderNotDraft,
                $"Bu işlem yalnız taslak siparişte yapılabilir; sipariş durumu {Status}.");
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

    // Kayıtlı ürünler kimlikle, henüz kaydedilmemiş ürünler (ör. demo seed) nesne kimliğiyle karşılaştırılır.
    private static List<OrderLine> ValidateLines(IEnumerable<OrderLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var validatedLines = lines.ToList();
        if (validatedLines.Count == 0)
        {
            throw new DomainRuleViolationException(
                DomainRule.OrderItemsRequired,
                "Sipariş en az bir kalem içermelidir.");
        }

        var persistedProductIds = new HashSet<int>();
        var transientProducts = new HashSet<Product>(ReferenceEqualityComparer.Instance);
        foreach (var line in validatedLines)
        {
            if (line.Product is null)
            {
                throw new ArgumentException("Sipariş kaleminin ürünü belirtilmelidir.", nameof(lines));
            }

            OrderItem.EnsureQuantity(line.Quantity);

            var isUnique = line.Product.Id > 0
                ? persistedProductIds.Add(line.Product.Id)
                : transientProducts.Add(line.Product);
            if (!isUnique)
            {
                throw new DomainRuleViolationException(
                    DomainRule.OrderDuplicateProduct,
                    "Aynı ürün siparişte birden fazla kalem olarak yer alamaz.");
            }
        }

        return validatedLines;
    }

    // Birim fiyatları ve toplam sınırını herhangi bir kalem değişmeden önce doğrular.
    private static decimal CalculateTotal(IReadOnlyList<PlannedItem> plannedItems)
    {
        decimal totalAmount = 0;

        try
        {
            foreach (var plannedItem in plannedItems)
            {
                if (!MonetaryAmount.IsValidPositive(plannedItem.UnitPrice))
                {
                    throw new DomainRuleViolationException(
                        DomainRule.OrderItemPriceInvalid,
                        "Sipariş kaleminin birim fiyatı pozitif ve saklanabilir aralıkta olmalıdır.");
                }

                totalAmount = checked(totalAmount + (plannedItem.UnitPrice * plannedItem.Line.Quantity));
            }
        }
        catch (OverflowException)
        {
            throw TotalOutOfRange();
        }

        return totalAmount > MonetaryAmount.Maximum ? throw TotalOutOfRange() : totalAmount;
    }

    private static DomainRuleViolationException TotalOutOfRange()
    {
        return new DomainRuleViolationException(
            DomainRule.OrderTotalOutOfRange,
            "Sipariş toplamı desteklenen tutar aralığını aşıyor.");
    }

    private sealed record PlannedItem(OrderLine Line, OrderItem? ExistingItem, decimal UnitPrice);
}
