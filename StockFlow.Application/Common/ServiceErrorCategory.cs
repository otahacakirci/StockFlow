namespace StockFlow.Application.Common;

/// <summary>
/// Beklenen Service hatalarını giriş doğrulama, eksik kayıt, iş kuralı ihlali ve eşzamanlılık çakışması olarak sınıflandırır.
/// </summary>
public enum ServiceErrorCategory
{
    Validation = 1,
    NotFound = 2,
    BusinessRule = 3,
    /// <summary>
    /// Satır sürümü uyuşmazlığı veya deadlock kurbanı; kalıcı değişiklik bırakılmaz, kullanıcı güncel veriyle yeniden dener (DEC-008).
    /// </summary>
    Conflict = 4
}
