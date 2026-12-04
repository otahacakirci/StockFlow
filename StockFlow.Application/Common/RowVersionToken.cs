namespace StockFlow.Application.Common;

/// <summary>
/// <c>RowVersion</c> satır sürümünün formlarda ve isteklerde taşınan opak metin karşılığı (base64, DEC-019).
/// Sorgu implementasyonları çıktıyı <see cref="Format"/> ile üretir; Service beklenen sürümü <see cref="Matches"/> ile
/// kalıcı sürümle karşılaştırır. Eksik veya bozuk token hiçbir sürümle eşleşmez.
/// </summary>
public static class RowVersionToken
{
    public static string Format(byte[] rowVersion)
    {
        ArgumentNullException.ThrowIfNull(rowVersion);
        return Convert.ToBase64String(rowVersion);
    }

    public static bool Matches(byte[] currentRowVersion, string? expectedToken)
    {
        ArgumentNullException.ThrowIfNull(currentRowVersion);
        return currentRowVersion.Length > 0
            && !string.IsNullOrEmpty(expectedToken)
            && string.Equals(Format(currentRowVersion), expectedToken, StringComparison.Ordinal);
    }
}
