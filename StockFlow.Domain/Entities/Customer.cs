namespace StockFlow.Domain.Entities;

/// <summary>
/// Satış siparişlerinin tarafı. Ad zorunludur; isteğe bağlı iletişim alanları kırpılır, boş değer <c>null</c> olur.
/// E-posta ve telefon biçim kontrolü Application'daki iletişim politikasındadır.
/// </summary>
public class Customer
{
    public const int MaximumNameLength = 150;

    private readonly List<Order> orders = [];

    private Customer()
    {
    }

    public int Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public string? Phone { get; private set; }

    public string? Address { get; private set; }

    public IReadOnlyCollection<Order> Orders => orders;

    public static Customer Create(string name, string? email, string? phone, string? address)
    {
        var customer = new Customer();
        customer.Update(name, email, phone, address);
        return customer;
    }

    public void Update(string name, string? email, string? phone, string? address)
    {
        var normalizedName = DomainGuard.RequiredText(name, MaximumNameLength, nameof(Name));
        var normalizedEmail = DomainGuard.OptionalText(email, ContactInformationLimits.MaximumEmailLength, nameof(Email));
        var normalizedPhone = DomainGuard.OptionalText(phone, ContactInformationLimits.MaximumPhoneLength, nameof(Phone));
        var normalizedAddress = DomainGuard.OptionalText(
            address,
            ContactInformationLimits.MaximumAddressLength,
            nameof(Address));

        Name = normalizedName;
        Email = normalizedEmail;
        Phone = normalizedPhone;
        Address = normalizedAddress;
    }
}
