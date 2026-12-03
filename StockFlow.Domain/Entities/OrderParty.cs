namespace StockFlow.Domain.Entities;

/// <summary>
/// Siparişin tarafı ve türü. Satış yalnız müşteriyle, satın alma yalnız tedarikçiyle kurulabildiği için tür ile taraf
/// arasındaki eşleşme yapısal olarak korunur (FR-ORD-04).
/// </summary>
public sealed class OrderParty
{
    private OrderParty(OrderType type, Customer? customer, Supplier? supplier)
    {
        Type = type;
        Customer = customer;
        Supplier = supplier;
    }

    public OrderType Type { get; }

    public Customer? Customer { get; }

    public Supplier? Supplier { get; }

    public static OrderParty Sale(Customer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);
        return new OrderParty(OrderType.Sale, customer, supplier: null);
    }

    public static OrderParty Purchase(Supplier supplier)
    {
        ArgumentNullException.ThrowIfNull(supplier);
        return new OrderParty(OrderType.Purchase, customer: null, supplier);
    }
}
