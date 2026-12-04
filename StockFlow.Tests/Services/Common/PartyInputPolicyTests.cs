using StockFlow.Application.Common;
using StockFlow.Application.Parties;

namespace StockFlow.Tests.Services.Common;

/// <summary>Müşteri ve tedarikçinin ortak ad + iletişim girdi politikası (DB'siz).</summary>
public sealed class PartyInputPolicyTests
{
    private static readonly PartyNameRule NameRule = new(
        "CompanyName",
        10,
        "test.name_required",
        "Ad zorunludur.",
        "test.name_too_long",
        "Ad en fazla 10 karakter olabilir.");

    private static readonly ContactInformationErrorCodes ContactCodes = new(
        "test.email_too_long",
        "test.email_invalid",
        "test.phone_too_long",
        "test.phone_invalid",
        "test.address_too_long");

    [Fact]
    public void ValidateAndNormalize_TrimsNameAndContactValues()
    {
        var result = PartyInputPolicy.ValidateAndNormalize(
            new PartyInput("  Office  ", "  contact@example.com ", "   ", null),
            NameRule,
            ContactCodes);

        Assert.True(result.IsSuccess);
        Assert.Equal(new PartyInput("Office", "contact@example.com", null, null), result.Value);
    }

    [Theory]
    [InlineData(null, "test.name_required")]
    [InlineData("   ", "test.name_required")]
    [InlineData("12345678901", "test.name_too_long")]
    public void ValidateAndNormalize_ReportsNameFirstOnItsFieldTogetherWithContactErrors(string? name, string code)
    {
        var result = PartyInputPolicy.ValidateAndNormalize(
            new PartyInput(name, "invalid-email", null, null),
            NameRule,
            ContactCodes);

        Assert.False(result.IsSuccess);
        Assert.Equal(
            [(code, "CompanyName"), (ContactCodes.EmailInvalid, "Email")],
            result.Errors.Select(error => (error.Code, error.Field!)));
        Assert.All(result.Errors, error => Assert.Equal(ServiceErrorCategory.Validation, error.Category));
    }
}
