using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace StockFlow.Infrastructure.Data;

/// <summary>
/// SQL Server benzersizlik (2601, 2627) ve kısıt çakışması (547) hatalarında ihlal edilen kısıtın adını bulur.
/// </summary>
/// <remarks>
/// Hata türü <see cref="SqlError.Number"/> ile belirlenir. <see cref="SqlError"/> kısıt adını ayrı bir alanda
/// taşımadığı için ad, mesajdaki ilk kısıt tanımlayıcısından (<c>UX_*</c>, <c>FK_*</c> vb.) okunur; mesajın sunucu
/// diline göre değişen cümleleri karşılaştırılmaz. 547 CHECK ihlallerinde de üretildiğinden, hangi adların beklenen
/// hata sayılacağına çağıran karar verir.
/// </remarks>
internal static partial class SqlServerConstraintViolation
{
    internal const int ConstraintConflictErrorNumber = 547;
    internal const int DuplicateKeyIndexErrorNumber = 2601;
    internal const int DuplicateKeyConstraintErrorNumber = 2627;

    /// <summary>
    /// Exception zincirindeki ilk kısıt ihlalinin kısıt adını döner; kısıt ihlali yoksa <c>null</c> döner.
    /// </summary>
    internal static string? FindConstraintName(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is not SqlException sqlException)
            {
                continue;
            }

            foreach (var error in sqlException.Errors.Cast<SqlError>())
            {
                if (error.Number is not (ConstraintConflictErrorNumber
                    or DuplicateKeyIndexErrorNumber
                    or DuplicateKeyConstraintErrorNumber))
                {
                    continue;
                }

                // Kısıt adı, kullanıcı verisi içerebilen yinelenen anahtar değerinden önce gelir; ilk eşleşme alınır.
                var match = ConstraintIdentifierRegex().Match(error.Message);
                if (match.Success)
                {
                    return match.Value;
                }
            }
        }

        return null;
    }

    [GeneratedRegex("(?<![A-Za-z0-9_])(?:AK|CK|FK|IX|PK|UX)_[A-Za-z0-9_]+", RegexOptions.CultureInvariant)]
    private static partial Regex ConstraintIdentifierRegex();
}
