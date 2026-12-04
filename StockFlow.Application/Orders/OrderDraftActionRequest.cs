namespace StockFlow.Application.Orders;

/// <summary>
/// Draft onay, iptal ve silme isteği: eylem sayfasının açıldığı andaki sipariş satır sürümü (DEC-019).
/// </summary>
public sealed record OrderDraftActionRequest
{
    /// <summary>Beklenen satır sürümü (<see cref="Common.RowVersionToken"/>); kalıcı sürümle eşleşmezse <c>Conflict</c>.</summary>
    public string? RowVersion { get; init; }
}
