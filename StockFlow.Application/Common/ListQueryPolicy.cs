namespace StockFlow.Application.Common;

/// <summary>
/// Liste isteklerinin ortak arama terimi ve whitelist enum normalizasyonu; sayfalama <see cref="ListPagingPolicy"/>'dedir.
/// </summary>
internal static class ListQueryPolicy
{
    /// <summary>Boş veya yalnız boşluk olan arama filtre uygulamaz; aksi hâlde baştaki ve sondaki boşluk atılır.</summary>
    internal static string? NormalizeSearchTerm(string? searchTerm)
    {
        return string.IsNullOrWhiteSpace(searchTerm) ? null : searchTerm.Trim();
    }

    /// <summary>Tanımsız veya verilmemiş sıralama varsayılana düşer.</summary>
    internal static TSortOrder NormalizeSortOrder<TSortOrder>(TSortOrder? requested, TSortOrder fallback)
        where TSortOrder : struct, Enum
    {
        return NormalizeFilter(requested) ?? fallback;
    }

    /// <summary>Tanımsız enum filtresi uygulanmaz.</summary>
    internal static TFilter? NormalizeFilter<TFilter>(TFilter? requested)
        where TFilter : struct, Enum
    {
        return requested is { } value && Enum.IsDefined(value) ? value : null;
    }
}
