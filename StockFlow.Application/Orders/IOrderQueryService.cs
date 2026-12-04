using StockFlow.Application.Common;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş listesi, detayı ve Draft düzenleme ekranı için salt-okunur sorgu sözleşmesini tanımlar.
/// </summary>
public interface IOrderQueryService
{
    /// <summary>
    /// Siparişleri tür/durum filtresi, güvenli tarih sıralaması ve normalize sayfalama ile listeler.
    /// </summary>
    Task<OrderListResponse> GetListAsync(
        OrderListRequest? query = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişi taraf, kalem ve Product projection'larıyla döndürür; kayıt yoksa kategorili hata üretir.
    /// </summary>
    Task<ServiceResult<OrderDetailResponse>> GetByIdAsync(
        int orderId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Yalnız Draft siparişin düzenleme ekranında kullanılacak mevcut taraf ve kalem verilerini döndürür.
    /// </summary>
    Task<ServiceResult<OrderDraftEditResponse>> GetDraftForEditAsync(
        int orderId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Draft formunun müşteri, tedarikçi ve ürün seçeneklerini birlikte döndürür; her liste ada göre sıralıdır.
    /// </summary>
    Task<OrderDraftFormOptionsResponse> GetDraftFormOptionsAsync(
        CancellationToken cancellationToken = default);
}
