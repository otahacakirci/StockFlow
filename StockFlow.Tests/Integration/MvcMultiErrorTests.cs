using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;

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
        var token = await MvcTestClient.GetAntiforgeryTokenAsync(client, path);

        using var response = await client.PostAsync(
            path,
            MvcTestClient.CreateForm(("__RequestVerificationToken", token)));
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
        var category = new Category { Name = "Eksik stok kategorisi" };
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

        var order = new Order
        {
            OrderNumber = Guid.NewGuid().ToString("N"),
            Type = OrderType.Sale,
            Status = OrderStatus.Draft,
            TotalAmount = 50m,
            Customer = new Customer { Name = "Eksik stok müşterisi" },
            Items =
            [
                new OrderItem { Product = products[0], Quantity = 5, UnitPrice = 5m },
                new OrderItem { Product = products[1], Quantity = 4, UnitPrice = 5m },
                new OrderItem { Product = products[2], Quantity = 1, UnitPrice = 5m }
            ]
        };
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();
        return order.Id;
    }

    private static Product CreateProduct(Category category, string name, string sku, int stock)
    {
        return new Product
        {
            Name = name,
            Sku = sku,
            Price = 5m,
            StockQuantity = stock,
            Category = category,
            StockMovements =
            [
                new StockMovement
                {
                    Type = StockMovementType.OpeningBalance,
                    Quantity = stock,
                    Description = "Açılış."
                }
            ]
        };
    }
}
