using StockFlow.Domain;
using StockFlow.Domain.Entities;

namespace StockFlow.Tests.Entities;

/// <summary>Category, Customer, Supplier ve OrderNumberCounter factory/güncelleme değişmezleri (DB'siz, AC-22).</summary>
public sealed class PartyAndCategoryTests
{
    [Fact]
    public void Category_CreateAndRename_TrimAndValidateName()
    {
        var category = Category.Create("  Kırtasiye ");
        category.Rename(" Ofis ");

        Assert.Equal("Ofis", category.Name);
        AssertRule(DomainRule.ValueRequired, () => category.Rename("   "));
        AssertRule(
            DomainRule.ValueTooLong,
            () => Category.Create(new string('k', Category.MaximumNameLength + 1)));
        Assert.Equal("Ofis", category.Name);
    }

    [Fact]
    public void Customer_NormalizesOptionalContactFields()
    {
        var customer = Customer.Create(" Ayşe Yılmaz ", " ayse@example.com ", "  ", null);

        Assert.Equal("Ayşe Yılmaz", customer.Name);
        Assert.Equal("ayse@example.com", customer.Email);
        Assert.Null(customer.Phone);
        Assert.Null(customer.Address);
    }

    [Fact]
    public void Customer_UpdateRejectsInvalidValuesWithoutPartialChange()
    {
        var customer = Customer.Create("Ayşe", "ayse@example.com", null, null);

        AssertRule(
            DomainRule.ValueTooLong,
            () => customer.Update(
                "Yeni Ad",
                null,
                null,
                new string('a', ContactInformationLimits.MaximumAddressLength + 1)));
        AssertRule(DomainRule.ValueRequired, () => customer.Update(" ", null, null, null));

        Assert.Equal("Ayşe", customer.Name);
        Assert.Equal("ayse@example.com", customer.Email);
    }

    [Fact]
    public void Supplier_ValidatesCompanyNameAndContactLengths()
    {
        var supplier = Supplier.Create(" Örnek Ltd. ", null, " +90 555 000 00 00 ", " Adres ");

        Assert.Equal("Örnek Ltd.", supplier.CompanyName);
        Assert.Equal("+90 555 000 00 00", supplier.Phone);
        Assert.Equal("Adres", supplier.Address);
        AssertRule(
            DomainRule.ValueTooLong,
            () => Supplier.Create(new string('s', Supplier.MaximumCompanyNameLength + 1), null, null, null));
        AssertRule(
            DomainRule.ValueTooLong,
            () => supplier.Update(
                "Örnek Ltd.",
                new string('e', ContactInformationLimits.MaximumEmailLength + 1),
                null,
                null));
        Assert.Null(supplier.Email);
    }

    [Fact]
    public void OrderNumberCounter_Create_ValidatesTypeYearAndValue()
    {
        var counter = OrderNumberCounter.Create(OrderType.Purchase, 2026, 4);

        Assert.Equal(OrderType.Purchase, counter.Type);
        Assert.Equal(2026, counter.Year);
        Assert.Equal(4, counter.LastValue);
        AssertRule(DomainRule.ValueOutOfRange, () => OrderNumberCounter.Create((OrderType)9, 2026, 1));
        AssertRule(DomainRule.ValueOutOfRange, () => OrderNumberCounter.Create(OrderType.Sale, 1999, 1));
        AssertRule(DomainRule.ValueOutOfRange, () => OrderNumberCounter.Create(OrderType.Sale, 2026, 0));
    }

    private static void AssertRule(DomainRule expected, Action action)
    {
        var exception = Assert.Throws<DomainRuleViolationException>(action);
        Assert.Equal(expected, exception.Rule);
    }

    private static void AssertRule(DomainRule expected, Func<object> action)
    {
        var exception = Assert.Throws<DomainRuleViolationException>(action);
        Assert.Equal(expected, exception.Rule);
    }
}
