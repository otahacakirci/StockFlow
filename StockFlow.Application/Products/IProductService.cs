using StockFlow.Application.Common;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Products;

/// <summary>
/// Ürünlerin güvenli giriş ve çıkış modelleriyle sorgulanmasını ve yönetilmesini tanımlar.
/// </summary>
public interface IProductService
{
    /// <summary>
    /// Ürünleri arama, kategori/düşük stok filtresi, güvenli sıralama ve normalize sayfalama ile listeler.
    /// </summary>
    Task<ServiceResult<ProductListResponse>> GetListAsync(
        ProductListRequest? query = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünü kategori bilgisi ve hesaplanan düşük stok durumuyla döndürür.
    /// </summary>
    Task<ServiceResult<ProductResponse>> GetByIdAsync(
        int productId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş formları için ürünleri yalnız kimlik, ad ve SKU bilgisiyle sıralı olarak döndürür.
    /// </summary>
    Task<ServiceResult<IReadOnlyList<ProductSelectionOptionResponse>>> GetSelectionOptionsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Doğrulanmış ürün bilgileri ve nonnegative başlangıç stoğuyla yeni ürün oluşturur; başlangıç stoğu sıfırdan büyükse aynı transaction içinde OpeningBalance hareketi yazar.
    /// </summary>
    Task<ServiceResult<ProductResponse>> CreateAsync(
        CreateProductRequest? input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünün düzenlenebilir alanlarını mevcut StockQuantity değerini değiştirmeden günceller.
    /// </summary>
    Task<ServiceResult<ProductResponse>> UpdateAsync(
        int productId,
        UpdateProductRequest? input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Yalnız OrderItem veya StockMovement geçmişi bulunmayan ürünü fiziksel olarak siler.
    /// </summary>
    Task<ServiceResult> DeleteAsync(
        int productId,
        CancellationToken cancellationToken = default);
}
