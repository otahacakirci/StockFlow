using StockFlow.Application.Common;

namespace StockFlow.Application.Orders;

/// <summary>
/// Draft sipariş yaşam döngüsünü ve onay sırasında atomik stok etkisini yöneten Service sözleşmesini tanımlar.
/// </summary>
public interface IOrderService
{
    /// <summary>
    /// Sunucu fiyat snapshot'larıyla Sale veya Purchase Draft oluşturur; geçersiz taraf, kullanıcı ya da kalemde kategorili hata döndürür. Draft oluşturma stok veya hareket üretmez.
    /// </summary>
    Task<ServiceResult<OrderMutationResult>> CreateDraftAsync(
        OrderDraftRequest input,
        string createdByUserId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Yalnız Draft siparişin tarafını ve kalemlerini günceller; kalan satırların fiyat snapshot'ını koruyup yeni ürünlerde güncel fiyatı kullanır. Eksik veya terminal siparişte beklenen hata, <see cref="OrderDraftRequest.RowVersion"/> kalıcı sürümle eşleşmezse Conflict döndürür ve stok değiştirmez; başarılı düzenleme satır sürümünü her zaman ilerletir.
    /// </summary>
    Task<ServiceResult<OrderMutationResult>> UpdateDraftAsync(
        int orderId,
        OrderDraftRequest input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Geçerli Draft'ı Sale için SaleOut, Purchase için PurchaseIn hareketiyle atomik olarak onaylar. Eşzamanlı onaylar sipariş ve ürün kilitleriyle sıralanır; aynı Draft yalnız bir kez onaylanır ve toplam stok düşüşü mevcut stoğu aşamaz. Herhangi bir doğrulama veya stok kuralı ihlalinde başarısız sonuç; beklenen satır sürümü (<see cref="OrderDraftActionRequest.RowVersion"/>) eşleşmezse veya eşzamanlılık çakışmasında Conflict döner; kalıcılaştırma hatasında transaction geri alınır.
    /// </summary>
    Task<ServiceResult<OrderMutationResult>> ConfirmDraftAsync(
        int orderId,
        OrderDraftActionRequest input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Yalnız Draft siparişi stok hareketi üretmeden terminal Cancelled durumuna geçirir; eksik veya terminal siparişte beklenen hata, bayat satır sürümünde Conflict döndürür.
    /// </summary>
    Task<ServiceResult<OrderMutationResult>> CancelDraftAsync(
        int orderId,
        OrderDraftActionRequest input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Yalnız hareket geçmişi bulunmayan Draft siparişi ve kalemlerini fiziksel olarak siler. Eksik, terminal veya hareketli siparişte kategorili hata, bayat satır sürümünde Conflict döndürür.
    /// </summary>
    Task<ServiceResult> DeleteDraftAsync(
        int orderId,
        OrderDraftActionRequest input,
        CancellationToken cancellationToken = default);
}
