namespace StockFlow.Domain.Entities;

/// <summary>
/// Para alanlarının (<c>decimal(18,2)</c>) ortak sınırları: fiyat, birim fiyat snapshot'ı ve sipariş toplamı aynı
/// kaynaktan doğrulanır.
/// </summary>
public static class MonetaryAmount
{
    /// <summary><c>decimal(18,2)</c> sütununun tutabildiği en büyük değer.</summary>
    public const decimal Maximum = 9_999_999_999_999_999.99m;

    /// <summary>Tutarın pozitif, en fazla iki ondalık basamaklı ve saklanabilir aralıkta olup olmadığını döndürür.</summary>
    public static bool IsValidPositive(decimal amount)
    {
        return amount > 0
            && amount <= Maximum
            && decimal.Round(amount, 2) == amount;
    }
}
