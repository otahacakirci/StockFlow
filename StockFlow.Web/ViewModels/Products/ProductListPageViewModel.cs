using StockFlow.Web.ViewModels.Categories;

namespace StockFlow.Web.ViewModels.Products;

public sealed record ProductListPageViewModel(
    ProductListViewModel Products,
    IReadOnlyList<CategorySelectionOptionViewModel> Categories);
