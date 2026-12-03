using StockFlow.Web.ViewModels.Categories;

namespace StockFlow.Web.ViewModels.Products;

public sealed record ProductEditPageViewModel(
    int Id,
    int CurrentStockQuantity,
    ProductUpdateInputModel Input,
    IReadOnlyList<CategorySelectionOptionViewModel> Categories,
    string ReturnUrl);
