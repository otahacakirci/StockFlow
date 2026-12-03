using StockFlow.Web.ViewModels.Customers;
using StockFlow.Web.ViewModels.Products;
using StockFlow.Web.ViewModels.Suppliers;

namespace StockFlow.Web.ViewModels.Orders;

public sealed record OrderDraftFormPageViewModel(
    int? OrderId,
    string? OrderNumber,
    decimal? CurrentTotalAmount,
    OrderDraftInputModel Input,
    IReadOnlyList<CustomerSelectionOptionViewModel> Customers,
    IReadOnlyList<SupplierSelectionOptionViewModel> Suppliers,
    IReadOnlyList<ProductSelectionOptionViewModel> Products,
    string ReturnUrl);
