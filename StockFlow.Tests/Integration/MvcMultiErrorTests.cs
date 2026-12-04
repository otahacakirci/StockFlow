using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Çoklu Service hatalarının gerçek pipeline'da tek yanıtta gösterildiğini kanıtlar (AC-15, AC-16).
/// </summary>
public sealed class MvcMultiErrorTests : MvcIntegrationTestBase
{
    [Fact]
    public async Task Confirm_WhenTwoSaleItemsAreShort_ListsBothAndChangesNothing()
    {
        var orderId = await SeedShortSaleDraftAsync();
        using var client = await CreateAdminClientAsync();
        var path = $"/Orders/Confirm/{orderId}";
        var page = await MvcTestClient.GetPageAsync(client, path);

        using var response = await client.PostAsync(
            path,
            MvcTestClient.CreateForm(
                ("RowVersion", MvcTestClient.ExtractInputValue(page, "RowVersion")),
                ("__RequestVerificationToken", MvcTestClient.ExtractAntiforgeryToken(page))));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(
            "<li>Birinci eksik ürün (SKU: SHORT-1) için yeterli stok bulunmuyor: istenen 5, mevcut 2.</li>",
            html,
            StringComparison.Ordinal);
        Assert.Contains(
            "<li>İkinci eksik ürün (SKU: SHORT-2) için yeterli stok bulunmuyor: istenen 4, mevcut 1.</li>",
            html,
            StringComparison.Ordinal);
        Assert.DoesNotContain("SKU: ENOUGH", html, StringComparison.Ordinal);

        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(OrderStatus.Draft, (await dbContext.Orders.SingleAsync()).Status);
        Assert.Equal(
            [2, 1, 10],
            await dbContext.Products.OrderBy(product => product.Id).Select(product => product.StockQuantity).ToListAsync());
        Assert.Equal(3, await dbContext.StockMovements.CountAsync());
        await StockLedgerAssertions.AssertLedgerMatchesStockAsync(dbContext);
    }

    [Fact]
    public async Task OrderCreate_WhenPartyAndProductAreMissing_ShowsBothFieldErrors()
    {
        using var client = await CreateAdminClientAsync();
        await SeedShortSaleDraftAsync();
        var token = await MvcTestClient.GetAntiforgeryTokenAsync(client, "/Orders/Create");

        using var response = await client.PostAsync(
            "/Orders/Create",
            MvcTestClient.CreateForm(
                ("Input.Type", ((int)OrderType.Sale).ToString()),
                ("Input.CustomerId", int.MaxValue.ToString()),
                ("Input.Items[0].ProductId", int.MaxValue.ToString()),
                ("Input.Items[0].Quantity", "1"),
                ("__RequestVerificationToken", token)));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertFieldError(html, "Input.CustomerId", "Sipariş için seçilen müşteri bulunamadı.");
        AssertFieldError(html, "Input.Items[0].ProductId", "1. sipariş kalemine ait ürün bulunamadı.");
    }

    private static void AssertFieldError(string html, string field, string message)
    {
        Assert.Matches(
            $"data-valmsg-for=\"{Regex.Escape(field)}\"[^>]*>(<span[^>]*>)?{Regex.Escape(message)}",
            html);
    }

    private async Task<HttpClient> CreateAdminClientAsync()
    {
        var client = CreateClient();
        using var login = await MvcTestClient.LoginAsync(client, StockFlowWebApplicationFactory.AdminEmail);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private async Task<int> SeedShortSaleDraftAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var category = NewCategory("Eksik stok kategorisi");
        Product[] products =
        [
            CreateProduct(category, "Birinci eksik ürün", "SHORT-1", stock: 2),
            CreateProduct(category, "İkinci eksik ürün", "SHORT-2", stock: 1),
            CreateProduct(category, "Yeterli ürün", "ENOUGH", stock: 10)
        ];

        // Kimlik sırası beklenen stok listesiyle eşleşsin diye ürünler tek tek kaydedilir.
        foreach (var product in products)
        {
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();
        }

        var order = NewSaleDraft(
            NewCustomer("Eksik stok müşterisi"),
            (products[0], 5),
            (products[1], 4),
            (products[2], 1));
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();
        return order.Id;
    }

    private static Product CreateProduct(Category category, string name, string sku, int stock)
    {
        // Başlangıç stoğu Domain'de siparişsiz OpeningBalance hareketiyle birlikte yazılır.
        return NewProduct(category, name: name, sku: sku, price: 5m, stockQuantity: stock);
    }
}
