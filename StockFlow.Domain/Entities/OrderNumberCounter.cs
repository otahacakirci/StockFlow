namespace StockFlow.Domain.Entities;

/// <summary>
/// Sipariş türü ve UTC yıl başına son verilen sipariş numarası sırasını tutar (DEC-016). Satır Draft oluşturma
/// transaction'ı içinde kilitlenerek artırılır; yeni yılın ilk siparişi sayaç satırını 1 ile oluşturur.
/// </summary>
public class OrderNumberCounter
{
    public OrderType Type { get; set; }

    public int Year { get; set; }

    public int LastValue { get; set; }
}
