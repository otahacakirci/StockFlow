namespace StockFlow.Application.Common;

/// <summary>
/// Değer döndürmeyen Service işlemlerinin başarı veya beklenen hata sonucunu temsil eder.
/// </summary>
public sealed class ServiceResult
{
    private ServiceResult(bool isSuccess, IReadOnlyList<ServiceError> errors)
    {
        IsSuccess = isSuccess;
        Errors = errors;
    }

    public bool IsSuccess { get; }

    /// <summary>İlk hata; sonucun kategorisini temsil eder. Başarıda <c>null</c>.</summary>
    public ServiceError? Error => Errors.Count > 0 ? Errors[0] : null;

    /// <summary>Bütün hatalar; başarıda boş.</summary>
    public IReadOnlyList<ServiceError> Errors { get; }

    /// <summary>
    /// Hata içermeyen başarılı bir işlem sonucu oluşturur.
    /// </summary>
    public static ServiceResult Success()
    {
        return new ServiceResult(true, []);
    }

    /// <summary>
    /// Verilen beklenen hatayı taşıyan başarısız bir işlem sonucu oluşturur; hata boş olamaz.
    /// </summary>
    public static ServiceResult Failure(ServiceError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new ServiceResult(false, [error]);
    }

    /// <summary>
    /// Aynı kategorideki bir veya daha çok hatayı sırasıyla taşıyan başarısız bir işlem sonucu oluşturur.
    /// </summary>
    public static ServiceResult Failure(IReadOnlyList<ServiceError> errors)
    {
        return new ServiceResult(false, ServiceErrorList.Snapshot(errors));
    }
}

/// <summary>
/// Başarıda tipli değer, beklenen başarısızlıkta ise güvenli Service hatası taşıyan sonucu temsil eder.
/// </summary>
public sealed class ServiceResult<T>
{
    private ServiceResult(bool isSuccess, T? value, IReadOnlyList<ServiceError> errors)
    {
        IsSuccess = isSuccess;
        Value = value;
        Errors = errors;
    }

    public bool IsSuccess { get; }

    public T? Value { get; }

    /// <summary>İlk hata; sonucun kategorisini temsil eder. Başarıda <c>null</c>.</summary>
    public ServiceError? Error => Errors.Count > 0 ? Errors[0] : null;

    /// <summary>Bütün hatalar; başarıda boş.</summary>
    public IReadOnlyList<ServiceError> Errors { get; }

    /// <summary>
    /// Boş olmayan dönüş değerini taşıyan başarılı bir sonuç oluşturur.
    /// </summary>
    public static ServiceResult<T> Success(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ServiceResult<T>(true, value, []);
    }

    /// <summary>
    /// Değer üretmeden verilen beklenen hatayı taşıyan başarısız bir sonuç oluşturur; hata boş olamaz.
    /// </summary>
    public static ServiceResult<T> Failure(ServiceError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new ServiceResult<T>(false, default, [error]);
    }

    /// <summary>
    /// Değer üretmeden aynı kategorideki bir veya daha çok hatayı sırasıyla taşıyan başarısız bir sonuç oluşturur.
    /// </summary>
    public static ServiceResult<T> Failure(IReadOnlyList<ServiceError> errors)
    {
        return new ServiceResult<T>(false, default, ServiceErrorList.Snapshot(errors));
    }
}
