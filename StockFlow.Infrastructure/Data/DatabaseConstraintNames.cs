namespace StockFlow.Infrastructure.Data;

/// <summary>
/// Service katmanının kısıt ihlallerini tipli sonuca eşlerken ayırt ettiği benzersiz indeks ve FK adlarını toplar.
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
}
