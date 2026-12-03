using System.ComponentModel.DataAnnotations;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Common;

/// <summary>
/// Customer ve Supplier iletişim alanlarının ortak normalizasyon ve doğrulama politikasını uygular.
/// </summary>
internal static class ContactInformationPolicy
{
    private const int MaximumEmailLength = ContactInformationLimits.MaximumEmailLength;
    private const int MaximumPhoneLength = ContactInformationLimits.MaximumPhoneLength;
    private const int MaximumAddressLength = ContactInformationLimits.MaximumAddressLength;
    private static readonly EmailAddressAttribute EmailValidator = new();
    private static readonly PhoneAttribute PhoneValidator = new();

    internal static ServiceResult<NormalizedContactInformation> ValidateAndNormalize(
        string? email,
        string? phone,
        string? address,
        ContactInformationErrorCodes errorCodes)
    {
        ArgumentNullException.ThrowIfNull(errorCodes);

        var normalizedContact = new NormalizedContactInformation(
            NormalizeOptional(email),
            NormalizeOptional(phone),
            NormalizeOptional(address));

        // Her alan bağımsız doğrulanır; alan başına en fazla bir hata üretilir.
        var errors = new List<ServiceError>();
        if (normalizedContact.Email?.Length > MaximumEmailLength)
        {
            errors.Add(Error(
                errorCodes.EmailTooLong,
                $"E-posta adresi en fazla {MaximumEmailLength} karakter olabilir.",
                nameof(NormalizedContactInformation.Email)));
        }
        else if (normalizedContact.Email is not null
            && !EmailValidator.IsValid(normalizedContact.Email))
        {
            errors.Add(Error(
                errorCodes.EmailInvalid,
                "Geçerli bir e-posta adresi girilmelidir.",
                nameof(NormalizedContactInformation.Email)));
        }

        if (normalizedContact.Phone?.Length > MaximumPhoneLength)
        {
            errors.Add(Error(
                errorCodes.PhoneTooLong,
                $"Telefon numarası en fazla {MaximumPhoneLength} karakter olabilir.",
                nameof(NormalizedContactInformation.Phone)));
        }
        else if (normalizedContact.Phone is not null
            && !PhoneValidator.IsValid(normalizedContact.Phone))
        {
            errors.Add(Error(
                errorCodes.PhoneInvalid,
                "Geçerli bir telefon numarası girilmelidir.",
                nameof(NormalizedContactInformation.Phone)));
        }

        if (normalizedContact.Address?.Length > MaximumAddressLength)
        {
            errors.Add(Error(
                errorCodes.AddressTooLong,
                $"Adres en fazla {MaximumAddressLength} karakter olabilir.",
                nameof(NormalizedContactInformation.Address)));
        }

        return errors.Count > 0
            ? ServiceResult<NormalizedContactInformation>.Failure(errors)
            : ServiceResult<NormalizedContactInformation>.Success(normalizedContact);
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static ServiceError Error(string code, string message, string field)
    {
        return new ServiceError(ServiceErrorCategory.Validation, code, message, field);
    }
}

internal sealed record ContactInformationErrorCodes(
    string EmailTooLong,
    string EmailInvalid,
    string PhoneTooLong,
    string PhoneInvalid,
    string AddressTooLong);

internal sealed record NormalizedContactInformation(
    string? Email,
    string? Phone,
    string? Address);
