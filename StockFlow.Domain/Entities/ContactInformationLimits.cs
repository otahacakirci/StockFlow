namespace StockFlow.Domain.Entities;

/// <summary>Customer ve Supplier'ın ortak isteğe bağlı iletişim alanlarının azami uzunlukları.</summary>
public static class ContactInformationLimits
{
    public const int MaximumEmailLength = 256;
    public const int MaximumPhoneLength = 32;
    public const int MaximumAddressLength = 500;
}
