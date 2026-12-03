using StockFlow.Application.Ports;

namespace StockFlow.Infrastructure.Data;

/// <summary>
/// Use-case'lerin tipli sonuca eşlediği benzersiz indeks ve FK adlarını ve bunların port karşılığını toplar.
/// Adlar uygulanmış şemayla aynı olmalıdır (bkz. <c>SqlServerConstraintViolationTests</c>).
/// </summary>
internal static class DatabaseConstraintNames
{
    internal const string ProductSkuUniqueIndex = "UX_Products_Sku";
    internal const string ProductCategoryForeignKey = "FK_Products_Categories_CategoryId";
    internal const string OrderCustomerForeignKey = "FK_Orders_Customers_CustomerId";
    internal const string OrderSupplierForeignKey = "FK_Orders_Suppliers_SupplierId";
    internal const string OrderItemProductForeignKey = "FK_OrderItems_Products_ProductId";
    internal const string StockMovementProductForeignKey = "FK_StockMovements_Products_ProductId";

    private static readonly Dictionary<string, PersistenceConstraint> PersistenceConstraints = new(StringComparer.Ordinal)
    {
        [ProductSkuUniqueIndex] = PersistenceConstraint.ProductSkuUnique,
        [ProductCategoryForeignKey] = PersistenceConstraint.ProductCategoryReference,
        [OrderCustomerForeignKey] = PersistenceConstraint.OrderCustomerReference,
        [OrderSupplierForeignKey] = PersistenceConstraint.OrderSupplierReference,
        [OrderItemProductForeignKey] = PersistenceConstraint.OrderItemProductReference,
        [StockMovementProductForeignKey] = PersistenceConstraint.StockMovementProductReference
    };

    /// <summary>Tanınan kısıt adının port karşılığını döner; listede olmayan kısıt için <c>null</c> döner.</summary>
    internal static PersistenceConstraint? ToPersistenceConstraint(string constraintName)
    {
        return PersistenceConstraints.TryGetValue(constraintName, out var constraint) ? constraint : null;
    }
}
