using StockFlow.Application.Customers;
using StockFlow.Application.Products;
using StockFlow.Application.Suppliers;

namespace StockFlow.Application.Orders;

/// <summary>
/// Draft oluşturma ve düzenleme formunun taraf ve ürün seçenekleri.
/// </summary>
public sealed record OrderDraftFormOptionsResponse(
    IReadOnlyList<CustomerSelectionOptionResponse> Customers,
    IReadOnlyList<SupplierSelectionOptionResponse> Suppliers,
    IReadOnlyList<ProductSelectionOptionResponse> Products);
