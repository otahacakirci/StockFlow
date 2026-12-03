namespace StockFlow.Domain.Entities;

/// <summary>
/// Sipariş türü ve UTC yıl başına son verilen sipariş numarası sırasını tutar (DEC-016). Uygulama akışında satır
/// Draft oluşturma transaction'ı içinde kilitli SQL ile artırılır; entity yalnız sayaç satırını açıkça yazan
/// akışlarda (demo seed) oluşturulur.
/// </summary>
public class OrderNumberCounter
{
    public const int MinimumYear = 2000;
    public const int MaximumYear = 9999;

    private OrderNumberCounter()
    {
    }

    public OrderType Type { get; private set; }

    public int Year { get; private set; }

    public int LastValue { get; private set; }

    public static OrderNumberCounter Create(OrderType type, int year, int lastValue)
    {
        if (!Enum.IsDefined(type))
        {
            throw new DomainRuleViolationException(DomainRule.ValueOutOfRange, "Sipariş türü geçersizdir.");
        }

        if (year is < MinimumYear or > MaximumYear)
        {
            throw new DomainRuleViolationException(
                DomainRule.ValueOutOfRange,
                $"Sayaç yılı {MinimumYear}–{MaximumYear} aralığında olmalıdır.");
        }

        if (lastValue <= 0)
        {
            throw new DomainRuleViolationException(
                DomainRule.ValueOutOfRange,
                "Sayaç değeri sıfırdan büyük olmalıdır.");
        }

        return new OrderNumberCounter
        {
            Type = type,
            Year = year,
            LastValue = lastValue
        };
    }
}
