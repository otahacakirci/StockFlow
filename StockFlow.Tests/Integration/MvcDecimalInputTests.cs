using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Categories;
using StockFlow.Application.Customers;
using StockFlow.Application.Dashboard;
using StockFlow.Application.Orders;
using StockFlow.Application.Products;
using StockFlow.Application.StockMovements;
using StockFlow.Application.Suppliers;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Ürün formunun gerçek pipeline'da binder → ViewModel → DTO → Service → port zincirinden geçtiğini ve composition
/// root'un bütün Application Service'lerini çözebildiğini kanıtlar.
/// </summary>
public sealed class MvcDecimalInputTests : MvcIntegrationTestBase
{
    [Fact]
    public async Task ProductCreate_RejectsDotDecimalWithFieldNamedMessageAndSavesTurkishDecimal()
    {
        using var client = CreateClient();
        var categoryId = await SeedCategoryAsync();
        using var login = await MvcTestClient.LoginAsync(client, StockFlowWebApplicationFactory.AdminEmail);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        var token = await MvcTestClient.GetAntiforgeryTokenAsync(client, "/Products/Create");

        using var rejected = await client.PostAsync(
            "/Products/Create",
            ProductForm(categoryId, "19.34", token));
        var rejectedHtml = WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Contains(
            "Fiyat alanını 19,34 biçiminde, virgülden sonra en fazla iki basamakla girin.",
            rejectedHtml,
            StringComparison.Ordinal);

        using var accepted = await client.PostAsync(
            "/Products/Create",
            ProductForm(categoryId, "19,34", token));

        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var product = await dbContext.Products.AsNoTracking().SingleAsync();
        Assert.Equal("Eşleme ürünü", product.Name);
        Assert.Equal("MAP-001", product.Sku);
        Assert.Equal(19.34m, product.Price);
        Assert.Equal(7, product.StockQuantity);
        Assert.Equal(3, product.MinimumStockQuantity);
        Assert.Equal(categoryId, product.CategoryId);
    }

    [Fact]
    public void CompositionRoot_ResolvesEveryApplicationServiceInRequestScope()
    {
        using var scope = Factory.Services.CreateScope();
        Type[] contracts =
        [
            typeof(ICategoryService),
            typeof(ICustomerService),
            typeof(IDashboardService),
            typeof(IOrderService),
            typeof(IOrderQueryService),
            typeof(IProductService),
            typeof(IStockMovementQueryService),
            typeof(ISupplierService)
        ];

        // Yeni bir public Service sözleşmesi bu listeye eklenmeden geçemez.
        var declared = typeof(ICategoryService).Assembly.GetExportedTypes()
            .Where(type => type.IsInterface && type.Name.EndsWith("Service", StringComparison.Ordinal));
        Assert.Equal(declared.OrderBy(type => type.Name), contracts.OrderBy(type => type.Name));

        Assert.All(contracts, contract => Assert.NotNull(scope.ServiceProvider.GetRequiredService(contract)));
    }

    private static FormUrlEncodedContent ProductForm(int categoryId, string price, string token)
    {
        return MvcTestClient.CreateForm(
            ("Input.Name", "Eşleme ürünü"),
            ("Input.Sku", "MAP-001"),
            ("Input.Price", price),
            ("Input.StockQuantity", "7"),
            ("Input.MinimumStockQuantity", "3"),
            ("Input.CategoryId", categoryId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("__RequestVerificationToken", token));
    }

    private async Task<int> SeedCategoryAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var category = Category.Create("Eşleme kategorisi");
        dbContext.Categories.Add(category);
        await dbContext.SaveChangesAsync();
        return category.Id;
    }
}
