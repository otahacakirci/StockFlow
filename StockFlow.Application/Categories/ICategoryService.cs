using StockFlow.Application.Common;

namespace StockFlow.Application.Categories;

/// <summary>
/// Kategorilerin güvenli giriş ve çıkış modelleriyle sorgulanmasını ve yönetilmesini tanımlar.
/// </summary>
public interface ICategoryService
{
    /// <summary>
    /// Kategorileri ad araması, güvenli sıralama ve normalize edilmiş sunucu taraflı sayfalama ile listeler.
    /// </summary>
    Task<ServiceResult<CategoryListResponse>> GetListAsync(
        CategoryListRequest? query = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Kategoriyi bağlı ürün sayısıyla döndürür; kayıt yoksa kategorili hata üretir.
    /// </summary>
    Task<ServiceResult<CategoryResponse>> GetByIdAsync(
        int categoryId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün filtreleri ve formları için kategorileri yalnız kimlik ve ad bilgisiyle sıralı olarak döndürür.
    /// </summary>
    Task<ServiceResult<IReadOnlyList<CategorySelectionOptionResponse>>> GetSelectionOptionsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Doğrulanmış ve normalize edilmiş adla yeni kategori oluşturur.
    /// </summary>
    Task<ServiceResult<CategoryResponse>> CreateAsync(
        CategoryRequest? input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Var olan kategorinin adını doğrulanmış ve normalize edilmiş değerle günceller.
    /// </summary>
    Task<ServiceResult<CategoryResponse>> UpdateAsync(
        int categoryId,
        CategoryRequest? input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Yalnızca bağlı ürünü bulunmayan kategoriyi fiziksel olarak siler.
    /// </summary>
    Task<ServiceResult> DeleteAsync(
        int categoryId,
        CancellationToken cancellationToken = default);
}
