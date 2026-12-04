using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Form düzeyi iyimser eşzamanlılığı gerçek pipeline'da kanıtlar (DEC-019, BR-CONC-07, AC-24): iki ayrı GET ile açılan
/// formlardan ilk gönderim kaydedilir; ikinci gönderim 409 alır, girilen değerler korunur, güncel değerler ve token
/// gösterilir ve kalıcı veri değişmez. Güncel token'la ikinci gönderim bilinçli olarak üzerine yazar.
/// </summary>
public sealed class MvcRowVersionTokenTests : MvcIntegrationTestBase
{
    [Fact]
    public async Task ProductEdit_WhenSecondFormWasOpenedBeforeFirstSave_Returns409AndKeepsInput()
    {
        var seed = await SeedAsync();
        using var firstUser = await CreateAdminClientAsync();
        using var secondUser = await CreateAdminClientAsync();
        var path = $"/Products/Edit/{seed.ProductId}";
        var firstPage = await MvcTestClient.GetPageAsync(firstUser, path);
        var secondPage = await MvcTestClient.GetPageAsync(secondUser, path);

        var first = await PostAsync(firstUser, path, firstPage, ProductFields(seed, "Birinci kullanıcının adı", "FIRST-USER"));
        Assert.Equal(HttpStatusCode.Redirect, first.Status);
        var savedVersion = await ProductVersionAsync(seed.ProductId);

        var second = await PostAsync(secondUser, path, secondPage, ProductFields(seed, "İkinci kullanıcının adı", "SECOND-USER"));

        Assert.Equal(HttpStatusCode.Conflict, second.Status);
        Assert.Contains("Ürün siz açtıktan sonra başka bir işlemle değişti.", second.Html, StringComparison.Ordinal);
        AssertInputValue(second.Html, "Input.Name", "İkinci kullanıcının adı");
        AssertInputValue(second.Html, "Input.Sku", "SECOND-USER");
        Assert.Contains("Kaydın güncel değerleri", second.Html, StringComparison.Ordinal);
        Assert.Contains("Birinci kullanıcının adı", second.Html, StringComparison.Ordinal);
        Assert.Equal(savedVersion, MvcTestClient.ExtractInputValue(second.Html, "Input.RowVersion"));
        var unchanged = await ProductAsync(seed.ProductId);
        Assert.Equal(("Birinci kullanıcının adı", "FIRST-USER", 10), (unchanged.Name, unchanged.Sku, unchanged.StockQuantity));
        Assert.Equal(savedVersion, RowVersionToken.Format(unchanged.RowVersion));

        // Güncel değerleri gören kullanıcının yeni token'la ikinci gönderimi bilinçli olarak üzerine yazar.
        var overwrite = await PostAsync(secondUser, path, second.Html, ProductFields(seed, "İkinci kullanıcının adı", "SECOND-USER"));
        Assert.Equal(HttpStatusCode.Redirect, overwrite.Status);
        var overwritten = await ProductAsync(seed.ProductId);
        Assert.Equal(("İkinci kullanıcının adı", "SECOND-USER", 10), (overwritten.Name, overwritten.Sku, overwritten.StockQuantity));
    }

    [Fact]
    public async Task OrderEdit_WhenSecondFormWasOpenedBeforeFirstSave_Returns409AndKeepsInput()
    {
        var seed = await SeedAsync();
        using var firstUser = await CreateAdminClientAsync();
        using var secondUser = await CreateAdminClientAsync();
        var path = $"/Orders/Edit/{seed.DraftOrderId}";
        var firstPage = await MvcTestClient.GetPageAsync(firstUser, path);
        var secondPage = await MvcTestClient.GetPageAsync(secondUser, path);

        var first = await PostAsync(firstUser, path, firstPage, DraftFields(seed, quantity: 4));
        Assert.Equal(HttpStatusCode.Redirect, first.Status);
        var savedVersion = await OrderVersionAsync(seed.DraftOrderId);

        var second = await PostAsync(secondUser, path, secondPage, DraftFields(seed, quantity: 7));

        Assert.Equal(HttpStatusCode.Conflict, second.Status);
        Assert.Contains("Sipariş siz açtıktan sonra başka bir işlemle değişti.", second.Html, StringComparison.Ordinal);
        AssertInputValue(second.Html, "Input.Items[0].Quantity", "7");
        Assert.Contains("Siparişin güncel hâli", second.Html, StringComparison.Ordinal);
        Assert.Contains("Token ürünü (TOKEN-1) × 4", second.Html, StringComparison.Ordinal);
        Assert.Equal(savedVersion, MvcTestClient.ExtractInputValue(second.Html, "Input.RowVersion"));
        Assert.Equal([4], await DraftQuantitiesAsync(seed.DraftOrderId));
    }

    [Fact]
    public async Task Confirm_WhenDraftChangedAfterConfirmationPageWasOpened_Returns409AndChangesNothing()
    {
        var seed = await SeedAsync();
        using var admin = await CreateAdminClientAsync();
        var confirmPath = $"/Orders/Confirm/{seed.DraftOrderId}";
        var confirmPage = await MvcTestClient.GetPageAsync(admin, confirmPath);
        var editPath = $"/Orders/Edit/{seed.DraftOrderId}";
        var edit = await PostAsync(admin, editPath, await MvcTestClient.GetPageAsync(admin, editPath), DraftFields(seed, quantity: 6));
        Assert.Equal(HttpStatusCode.Redirect, edit.Status);
        var movementsBefore = await MovementCountAsync();

        var staleConfirm = await PostAsync(admin, confirmPath, confirmPage);

        // Onay, kullanıcının görmediği kalemleri uygulamaz; güncel onay sayfası yeni token'la yeniden gösterilir.
        Assert.Equal(HttpStatusCode.Conflict, staleConfirm.Status);
        Assert.Contains("Evet, siparişi onayla", staleConfirm.Html, StringComparison.Ordinal);
        Assert.Equal(await OrderVersionAsync(seed.DraftOrderId), MvcTestClient.ExtractInputValue(staleConfirm.Html, "RowVersion"));
        Assert.Equal(OrderStatus.Draft, await OrderStatusAsync(seed.DraftOrderId));
        Assert.Equal(10, await StockAsync(seed.ProductId));
        Assert.Equal(movementsBefore, await MovementCountAsync());

        var confirm = await PostAsync(admin, confirmPath, staleConfirm.Html);
        Assert.Equal(HttpStatusCode.Redirect, confirm.Status);
        Assert.Equal(OrderStatus.Confirmed, await OrderStatusAsync(seed.DraftOrderId));
        Assert.Equal(4, await StockAsync(seed.ProductId));
    }

    [Theory]
    [InlineData("Cancel")]
    [InlineData("Delete")]
    public async Task DraftAction_WhenDraftChangedAfterPageWasOpened_Returns409AndKeepsDraft(string action)
    {
        var seed = await SeedAsync();
        using var admin = await CreateAdminClientAsync();
        var actionPath = $"/Orders/{action}/{seed.DraftOrderId}";
        var actionPage = await MvcTestClient.GetPageAsync(admin, actionPath);
        var editPath = $"/Orders/Edit/{seed.DraftOrderId}";
        var edit = await PostAsync(admin, editPath, await MvcTestClient.GetPageAsync(admin, editPath), DraftFields(seed, quantity: 3));
        Assert.Equal(HttpStatusCode.Redirect, edit.Status);

        var stale = await PostAsync(admin, actionPath, actionPage);

        Assert.Equal(HttpStatusCode.Conflict, stale.Status);
        Assert.Equal(await OrderVersionAsync(seed.DraftOrderId), MvcTestClient.ExtractInputValue(stale.Html, "RowVersion"));
        Assert.Equal(OrderStatus.Draft, await OrderStatusAsync(seed.DraftOrderId));
        Assert.Equal([3], await DraftQuantitiesAsync(seed.DraftOrderId));
    }

    private static (string Key, string Value)[] ProductFields(SeededRecords seed, string name, string sku)
    {
        return
        [
            ("Input.Name", name),
            ("Input.Sku", sku),
            ("Input.Price", "12,50"),
            ("Input.MinimumStockQuantity", "2"),
            ("Input.CategoryId", Text(seed.CategoryId))
        ];
    }

    private static (string Key, string Value)[] DraftFields(SeededRecords seed, int quantity)
    {
        return
        [
            ("Input.Type", Text((int)OrderType.Sale)),
            ("Input.CustomerId", Text(seed.CustomerId)),
            ("Input.Items[0].ProductId", Text(seed.ProductId)),
            ("Input.Items[0].Quantity", Text(quantity))
        ];
    }

    // Tarayıcı gibi açılan sayfanın antiforgery ve satır sürümü gizli alanlarını geri gönderir.
    private static async Task<(HttpStatusCode Status, string Html)> PostAsync(
        HttpClient client,
        string path,
        string openedPage,
        params (string Key, string Value)[] fields)
    {
        var rowVersionField = MvcTestClient.HasInput(openedPage, "Input.RowVersion") ? "Input.RowVersion" : "RowVersion";
        using var response = await client.PostAsync(
            path,
            MvcTestClient.CreateForm(
            [
                .. fields,
                (rowVersionField, MvcTestClient.ExtractInputValue(openedPage, rowVersionField)),
                ("__RequestVerificationToken", MvcTestClient.ExtractAntiforgeryToken(openedPage))
            ]));

        return (response.StatusCode, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }

    private static void AssertInputValue(string html, string name, string value)
    {
        Assert.Matches(
            $"<input(?=[^>]*\\sname=\"{Regex.Escape(name)}\")(?=[^>]*\\svalue=\"{Regex.Escape(value)}\")[^>]*>",
            html);
    }

    private static string Text(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private async Task<HttpClient> CreateAdminClientAsync()
    {
        var client = CreateClient();
        using var login = await MvcTestClient.LoginAsync(client, StockFlowWebApplicationFactory.AdminEmail);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private Task<Product> ProductAsync(int productId)
    {
        return QueryAsync(dbContext => dbContext.Products.AsNoTracking().SingleAsync(product => product.Id == productId));
    }

    private async Task<T> QueryAsync<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private Task<string> ProductVersionAsync(int productId)
    {
        return QueryAsync(dbContext => RowVersions.OfProductAsync(dbContext, productId));
    }

    private Task<string> OrderVersionAsync(int orderId)
    {
        return QueryAsync(dbContext => RowVersions.OfOrderAsync(dbContext, orderId));
    }

    private Task<OrderStatus> OrderStatusAsync(int orderId)
    {
        return QueryAsync(dbContext => dbContext.Orders
            .Where(order => order.Id == orderId)
            .Select(order => order.Status)
            .SingleAsync());
    }

    private Task<List<int>> DraftQuantitiesAsync(int orderId)
    {
        return QueryAsync(dbContext => dbContext.OrderItems
            .Where(item => item.OrderId == orderId)
            .OrderBy(item => item.Id)
            .Select(item => item.Quantity)
            .ToListAsync());
    }

    private Task<int> StockAsync(int productId)
    {
        return QueryAsync(dbContext => dbContext.Products
            .Where(product => product.Id == productId)
            .Select(product => product.StockQuantity)
            .SingleAsync());
    }

    private Task<int> MovementCountAsync()
    {
        return QueryAsync(dbContext => dbContext.StockMovements.CountAsync());
    }

    private async Task<SeededRecords> SeedAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var category = NewCategory("Token kategorisi");
        var product = NewProduct(category, name: "Token ürünü", sku: "TOKEN-1", price: 12.50m, stockQuantity: 10);
        var customer = NewCustomer("Token müşterisi");
        var draft = NewSaleDraft(customer, (product, 2));
        dbContext.AddRange(category, product, customer, draft);
        await dbContext.SaveChangesAsync();
        return new SeededRecords(category.Id, product.Id, customer.Id, draft.Id);
    }

    private sealed record SeededRecords(int CategoryId, int ProductId, int CustomerId, int DraftOrderId);
}
