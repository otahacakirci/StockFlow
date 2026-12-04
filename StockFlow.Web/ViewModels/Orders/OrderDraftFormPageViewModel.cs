using StockFlow.Web.ViewModels.Customers;
using StockFlow.Web.ViewModels.Products;
using StockFlow.Web.ViewModels.Suppliers;

namespace StockFlow.Web.ViewModels.Orders;

/// <summary>
/// Draft oluşturma/düzenleme sayfası. <see cref="ConflictingOrder"/> yalnız satır sürümü çakışmasında doludur ve
/// siparişin güncel tarafını ve kalemlerini girilen değerlerin yanında gösterir (DEC-019).
/// </summary>
public sealed record OrderDraftFormPageViewModel(
    int? OrderId,
    string? OrderNumber,
    decimal? CurrentTotalAmount,
    OrderDraftInputModel Input,
    IReadOnlyList<CustomerSelectionOptionViewModel> Customers,
    IReadOnlyList<SupplierSelectionOptionViewModel> Suppliers,
    IReadOnlyList<ProductSelectionOptionViewModel> Products,
    string ReturnUrl,
    OrderDetailViewModel? ConflictingOrder = null);
