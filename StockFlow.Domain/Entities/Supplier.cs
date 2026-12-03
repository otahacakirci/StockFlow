namespace StockFlow.Domain.Entities;

/// <summary>
/// Satın alma siparişlerinin tarafı. Şirket adı zorunludur; isteğe bağlı iletişim alanları kırpılır, boş değer
/// <c>null</c> olur. E-posta ve telefon biçim kontrolü Application'daki iletişim politikasındadır.
/// </summary>
public class Supplier
{
    public const int MaximumCompanyNameLength = 200;

    private readonly List<Order> orders = [];

    private Supplier()
    {
    }

    public int Id { get; private set; }

    public string CompanyName { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public string? Phone { get; private set; }

    public string? Address { get; private set; }

    public IReadOnlyCollection<Order> Orders => orders;

    public static Supplier Create(string companyName, string? email, string? phone, string? address)
    {
        var supplier = new Supplier();
        supplier.Update(companyName, email, phone, address);
        return supplier;
    }

    public void Update(string companyName, string? email, string? phone, string? address)
    {
        var normalizedCompanyName = DomainGuard.RequiredText(
            companyName,
            MaximumCompanyNameLength,
            nameof(CompanyName));
        var normalizedEmail = DomainGuard.OptionalText(email, ContactInformationLimits.MaximumEmailLength, nameof(Email));
        var normalizedPhone = DomainGuard.OptionalText(phone, ContactInformationLimits.MaximumPhoneLength, nameof(Phone));
        var normalizedAddress = DomainGuard.OptionalText(
            address,
            ContactInformationLimits.MaximumAddressLength,
            nameof(Address));

        CompanyName = normalizedCompanyName;
        Email = normalizedEmail;
        Phone = normalizedPhone;
        Address = normalizedAddress;
    }
}
