namespace StockFlow.Application.Ports;

/// <summary>
/// Ön kontrolü yazım/silme anındaki yarışla aşılabilen ve use-case'in tipli hataya eşlediği veritabanı kuralları
/// (DEC-013). Fiziksel kısıt adları ve SQL hata sınıflandırması Infrastructure'dadır.
/// </summary>
public enum PersistenceConstraint
{
    ProductSkuUnique = 1,
    ProductCategoryReference = 2,
    OrderCustomerReference = 3,
    OrderSupplierReference = 4,
    OrderItemProductReference = 5,
    StockMovementProductReference = 6
}
