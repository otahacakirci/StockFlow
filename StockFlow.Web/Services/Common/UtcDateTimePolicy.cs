namespace StockFlow.Web.Services.Common;

/// <summary>
/// Saklanan zaman damgalarının çıktı modellerine ve UTC gün filtrelerine çevrilmesinin tek kaynağıdır.
/// </summary>
internal static class UtcDateTimePolicy
{
    /// <summary>
    /// <c>datetime2</c> offset taşımaz ve EF Core değeri <see cref="DateTimeKind.Unspecified"/> okur;
    /// saklanan değer sözleşme gereği UTC'dir.
    /// </summary>
    public static DateTimeOffset FromStorage(DateTime storedUtc)
    {
        return new DateTimeOffset(DateTime.SpecifyKind(storedUtc, DateTimeKind.Utc));
    }

    /// <summary>Yarı-açık aralığın dahil alt sınırı: günün UTC 00:00 anı.</summary>
    public static DateTime StartInclusive(DateOnly startDate)
    {
        return startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
    }

    /// <summary>
    /// Yarı-açık aralığın hariç üst sınırı: bitiş gününü izleyen günün UTC 00:00 anı.
    /// Takvimin son gününden sonrası olmadığı için o günde üst sınır yoktur (<c>null</c>).
    /// </summary>
    public static DateTime? EndExclusive(DateOnly endDate)
    {
        return endDate == DateOnly.MaxValue
            ? null
            : StartInclusive(endDate.AddDays(1));
    }
}
