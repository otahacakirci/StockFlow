using StockFlow.Application.Common;

namespace StockFlow.Application.Parties;

/// <summary>
/// Sipariş tarafının (müşteri veya tedarikçi) ad ve iletişim girdisini doğrular. Ad kuralının kodu, mesajı ve alanı
/// domain'e aittir; iletişim alanları <see cref="ContactInformationPolicy"/> ile ortaktır.
/// </summary>
internal static class PartyInputPolicy
{
    /// <summary>Önce ad, sonra iletişim alanlarının bütün hatalarını birlikte döner (NFR-ERR-06).</summary>
    internal static ServiceResult<PartyInput> ValidateAndNormalize(
        PartyInput input,
        PartyNameRule nameRule,
        ContactInformationErrorCodes contactErrorCodes)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(nameRule);

        var errors = new List<ServiceError>();
        var name = input.Name?.Trim() ?? string.Empty;

        if (name.Length == 0)
        {
            errors.Add(NameError(nameRule, nameRule.RequiredCode, nameRule.RequiredMessage));
        }
        else if (name.Length > nameRule.MaximumLength)
        {
            errors.Add(NameError(nameRule, nameRule.TooLongCode, nameRule.TooLongMessage));
        }

        var contactResult = ContactInformationPolicy.ValidateAndNormalize(
            input.Email,
            input.Phone,
            input.Address,
            contactErrorCodes);
        errors.AddRange(contactResult.Errors);
        if (errors.Count > 0)
        {
            return ServiceResult<PartyInput>.Failure(errors);
        }

        var contact = contactResult.Value!;
        return ServiceResult<PartyInput>.Success(new PartyInput(name, contact.Email, contact.Phone, contact.Address));
    }

    private static ServiceError NameError(PartyNameRule rule, string code, string message)
    {
        return new ServiceError(ServiceErrorCategory.Validation, code, message, rule.Field);
    }
}

/// <summary>Müşteri adı veya şirket adı ile ortak iletişim alanları.</summary>
internal sealed record PartyInput(
    string? Name,
    string? Email,
    string? Phone,
    string? Address);

/// <summary>Tarafın ad alanı kuralı; <paramref name="Field"/> istek özelliğinin adıdır.</summary>
internal sealed record PartyNameRule(
    string Field,
    int MaximumLength,
    string RequiredCode,
    string RequiredMessage,
    string TooLongCode,
    string TooLongMessage);
