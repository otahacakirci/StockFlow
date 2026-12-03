using StockFlow.Web.Services.Categories;
using StockFlow.Web.Services.Customers;
using StockFlow.Web.Services.Orders;
using StockFlow.Web.Services.Products;
using StockFlow.Web.Services.Suppliers;

namespace StockFlow.Tests.Services.Common;

public sealed class ServiceErrorCodeOwnershipTests
{
    [Fact]
    public void CompatibilityAliases_UseCanonicalDomainErrorCodes()
    {
        Assert.Equal(
            CategoryServiceErrorCodes.CategoryNotFound,
            ProductServiceErrorCodes.CategoryNotFound);
        Assert.Equal(
            CustomerServiceErrorCodes.CustomerNotFound,
            OrderServiceErrorCodes.CustomerNotFound);
        Assert.Equal(
            SupplierServiceErrorCodes.SupplierNotFound,
            OrderServiceErrorCodes.SupplierNotFound);
        Assert.Equal(
            ProductServiceErrorCodes.ProductNotFound,
            OrderServiceErrorCodes.ProductNotFound);
        Assert.Equal(
            ProductServiceErrorCodes.PriceInvalid,
            OrderServiceErrorCodes.InvalidProductPrice);
    }
}
