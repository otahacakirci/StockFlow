using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Benzersizlik ve FK yarışlarının gerçek pipeline'da 500 yerine 400/409 döndüğünü kanıtlar (AC-13).
/// </summary>
public sealed class MvcConstraintRaceTests : MvcIntegrationTestBase
{
    private const string RacingSku = "MVC-RACE-SKU";

    [Fact]
    public async Task ProductCreate_WhenSkuRaceOccurs_Returns400WithFieldMessage()
    {
        var categoryId = await SeedCategoryAsync();

        var (status, html) = await PostDuringRaceAsync<Product>(
            EntityState.Added,
            async () => await SeedProductAsync(categoryId, RacingSku),
            "/Products/Create",
            ("Input.Name", "Yarışan ürün"),
            ("Input.Sku", RacingSku),
            ("Input.Price", "10,00"),
            ("Input.StockQuantity", "0"),
            ("Input.MinimumStockQuantity", "0"),
            ("Input.CategoryId", categoryId.ToString()));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("Bu SKU başka bir ürün tarafından kullanılıyor.", html, StringComparison.Ordinal);
        Assert.Contains($"value=\"{RacingSku}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProductEdit_WhenSkuRaceOccurs_Returns400WithFieldMessage()
    {
        var categoryId = await SeedCategoryAsync();
        var productId = await SeedProductAsync(categoryId, "MVC-ORIGINAL-SKU");

        var (status, html) = await PostDuringRaceAsync<Product>(
            EntityState.Modified,
            async () => await SeedProductAsync(categoryId, RacingSku),
            $"/Products/Edit/{productId}",
            ("Input.Name", "Yarışan ürün"),
            ("Input.Sku", RacingSku),
            ("Input.Price", "10,00"),
            ("Input.MinimumStockQuantity", "0"),
            ("Input.CategoryId", categoryId.ToString()));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("Bu SKU başka bir ürün tarafından kullanılıyor.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProductDelete_WhenHistoryRaceOccurs_Returns409()
    {
        var productId = await SeedProductAsync(await SeedCategoryAsync(), RacingSku);

        var (status, html) = await PostDuringRaceAsync<Product>(
            EntityState.Deleted,
            () => SeedOrderAsync(productId, customerId: null, supplierId: null),
            $"/Products/Delete/{productId}");

        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("geçmişi bulunan ürün fiziksel olarak silinemez", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CategoryDelete_WhenProductRaceOccurs_Returns409()
    {
        var categoryId = await SeedCategoryAsync();

        var (status, html) = await PostDuringRaceAsync<Category>(
            EntityState.Deleted,
            async () => await SeedProductAsync(categoryId, RacingSku),
            $"/Categories/Delete/{categoryId}");

        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("Bağlı ürünü bulunan kategori", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CustomerDelete_WhenOrderRaceOccurs_Returns409()
    {
        var productId = await SeedProductAsync(await SeedCategoryAsync(), RacingSku);
        var customerId = await SeedAsync(NewCustomer("Yarışan müşteri"), customer => customer.Id);

        var (status, html) = await PostDuringRaceAsync<Customer>(
            EntityState.Deleted,
            () => SeedOrderAsync(productId, customerId, supplierId: null),
            $"/Customers/Delete/{customerId}");

        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("Sipariş geçmişi bulunan müşteri", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SupplierDelete_WhenOrderRaceOccurs_Returns409()
    {
        var productId = await SeedProductAsync(await SeedCategoryAsync(), RacingSku);
        var supplierId = await SeedAsync(NewSupplier("Yarışan tedarikçi"), supplier => supplier.Id);

        var (status, html) = await PostDuringRaceAsync<Supplier>(
            EntityState.Deleted,
            () => SeedOrderAsync(productId, customerId: null, supplierId),
            $"/Suppliers/Delete/{supplierId}");

        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("Sipariş geçmişi bulunan tedarikçi", html, StringComparison.Ordinal);
    }

    private async Task<(HttpStatusCode Status, string Html)> PostDuringRaceAsync<TEntity>(
        EntityState state,
        Func<Task> concurrentWrite,
        string path,
        params (string Key, string Value)[] fields)
        where TEntity : class
    {
        var race = new ConcurrentWriteBeforeSaveInterceptor(
            context => context.ChangeTracker.Entries<TEntity>().Any(entry => entry.State == state),
            _ => concurrentWrite());
        using var racingFactory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<ApplicationDbContext>(options => options.AddInterceptors(race))));
        using var client = racingFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });
        using var login = await MvcTestClient.LoginAsync(client, StockFlowWebApplicationFactory.AdminEmail);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        var page = await MvcTestClient.GetPageAsync(client, path);
        (string Key, string Value)[] hiddenFields = MvcTestClient.HasInput(page, "Input.RowVersion")
            ? [("Input.RowVersion", MvcTestClient.ExtractInputValue(page, "Input.RowVersion"))]
            : [];

        // Tarayıcı gibi formun satır sürümü gizli alanı da geri gönderilir (DEC-019).
        using var response = await client.PostAsync(
            path,
            MvcTestClient.CreateForm(
                [.. fields, .. hiddenFields, ("__RequestVerificationToken", MvcTestClient.ExtractAntiforgeryToken(page))]));

        Assert.True(race.HasFired);
        return (response.StatusCode, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }

    // Yarışan yazımlar interceptor taşımayan ana hostun bağlamıyla yapılır.
    private async Task<int> SeedAsync<TEntity>(TEntity entity, Func<TEntity, int> getId)
        where TEntity : class
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Add(entity);
        await dbContext.SaveChangesAsync();
        return getId(entity);
    }

    private Task<int> SeedCategoryAsync()
    {
        return SeedAsync(NewCategory("Yarış kategorisi"), category => category.Id);
    }

    private Task<int> SeedProductAsync(int categoryId, string sku)
    {
        return SeedAsync(
            NewProduct(categoryId, name: "Mevcut ürün", sku: sku, price: 5m),
            product => product.Id);
    }

    private async Task<int> SeedOrderAsync(int productId, int? customerId, int? supplierId)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var party = supplierId.HasValue
            ? OrderParty.Purchase(await dbContext.Suppliers.SingleAsync(supplier => supplier.Id == supplierId.Value))
            : OrderParty.Sale(customerId.HasValue
                ? await dbContext.Customers.SingleAsync(customer => customer.Id == customerId.Value)
                : NewCustomer("Yarış siparişi müşterisi"));
        var product = await dbContext.Products.SingleAsync(candidate => candidate.Id == productId);
        var order = NewDraft(party, DefaultDateUtc, (product, 1));
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();
        return order.Id;
    }
}
