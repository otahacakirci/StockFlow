namespace StockFlow.Application.Common;

/// <summary>
/// Çoklu hata taşıyan sonuçların sözleşmesini uygular: liste boş olamaz, <c>null</c> öğe içeremez ve
/// HTTP eşlemesi belirsizleşmesin diye bütün hatalar aynı kategoridedir.
/// </summary>
internal static class ServiceErrorList
{
    public static IReadOnlyList<ServiceError> Snapshot(IReadOnlyList<ServiceError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        var snapshot = errors.ToArray();
        if (snapshot.Length == 0)
        {
            throw new ArgumentException("Başarısız sonuç en az bir hata taşımalıdır.", nameof(errors));
        }

        if (snapshot.Any(error => error is null))
        {
            throw new ArgumentException("Hata listesi boş öğe içeremez.", nameof(errors));
        }

        if (snapshot.Any(error => error.Category != snapshot[0].Category))
        {
            throw new ArgumentException("Bir sonuçtaki bütün hatalar aynı kategoride olmalıdır.", nameof(errors));
        }

        return Array.AsReadOnly(snapshot);
    }
}
