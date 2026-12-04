using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Draft sipariş girdisi; birim fiyat ve toplam taşımaz. <see cref="RowVersion"/> yalnız düzenlemede denetlenir,
/// oluşturmada yok sayılır (DEC-019).
/// </summary>
public sealed record OrderDraftRequest
{
    public OrderType Type { get; init; }

    public int? CustomerId { get; init; }

    public int? SupplierId { get; init; }

    public IReadOnlyList<OrderItemRequest> Items { get; init; } = [];

    /// <summary>Düzenleme formunun açıldığı andaki satır sürümü; kalıcı sürümle eşleşmezse <c>Conflict</c>.</summary>
    public string? RowVersion { get; init; }
}
