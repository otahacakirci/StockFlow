namespace StockFlow.Domain;

/// <summary>Entity'lerin metin alanı normalizasyonu ve uzunluk korumaları.</summary>
internal static class DomainGuard
{
    /// <summary>Değeri kırpar; boşsa veya azami uzunluğu aşıyorsa kural ihlali fırlatır.</summary>
    internal static string RequiredText(string? value, int maximumLength, string fieldName)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            throw new DomainRuleViolationException(
                DomainRule.ValueRequired,
                $"'{fieldName}' alanı zorunludur.");
        }

        return EnsureMaximumLength(normalized, maximumLength, fieldName);
    }

    /// <summary>Değeri kırpar, boş değeri <c>null</c> yapar; azami uzunluğu aşıyorsa kural ihlali fırlatır.</summary>
    internal static string? OptionalText(string? value, int maximumLength, string fieldName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : EnsureMaximumLength(value.Trim(), maximumLength, fieldName);
    }

    private static string EnsureMaximumLength(string value, int maximumLength, string fieldName)
    {
        if (value.Length > maximumLength)
        {
            throw new DomainRuleViolationException(
                DomainRule.ValueTooLong,
                $"'{fieldName}' alanı en fazla {maximumLength} karakter olabilir.");
        }

        return value;
    }
}
