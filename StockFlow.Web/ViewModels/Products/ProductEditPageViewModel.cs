using StockFlow.Web.ViewModels.Categories;

namespace StockFlow.Web.ViewModels.Products;

/// <summary>
/// Ürün düzenleme sayfası. <see cref="ConflictingProduct"/> yalnız satır sürümü çakışmasında doludur ve kaydın güncel
/// değerlerini girilen değerlerin yanında gösterir (DEC-019).
/// </summary>
public sealed record ProductEditPageViewModel(
    int Id,
    int CurrentStockQuantity,
    ProductUpdateInputModel Input,
    IReadOnlyList<CategorySelectionOptionViewModel> Categories,
    string ReturnUrl,
    ProductViewModel? ConflictingProduct = null);
