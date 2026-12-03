namespace StockFlow.Application.Ports;

/// <summary>
/// Bir repository'nin izlenen değişikliklerini yazma, atma ve kayıt hatasını sınıflandırma sözleşmesi.
/// Aynı istek kapsamındaki repository'ler tek değişiklik izleyicisini paylaşır.
/// </summary>
public interface ITrackedChanges
{
    /// <summary>İzlenen bütün değişiklikleri tek kayıt çağrısıyla yazar.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>İzlenen varlıkları bırakır; yazılmamış değişiklik sonraki kayda taşınmaz.</summary>
    void DiscardChanges();

    /// <summary>Exception satır sürümü uyuşmazlığı veya deadlock kurbanı ise <c>true</c> döner (DEC-008).</summary>
    bool IsConcurrencyConflict(Exception exception);

    /// <summary>Exception tanınan bir kısıt ihlaliyse karşılığını, değilse <c>null</c> döner.</summary>
    PersistenceConstraint? FindViolatedConstraint(Exception exception);
}
