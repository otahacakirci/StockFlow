using StockFlow.Web.ViewModels.Categories;

namespace StockFlow.Web.ViewModels.Products;

public sealed record ProductCreatePageViewModel(
    ProductCreateInputModel Input,
    IReadOnlyList<CategorySelectionOptionViewModel> Categories);
