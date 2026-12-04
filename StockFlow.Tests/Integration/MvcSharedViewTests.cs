using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Ortak görünüm bileşenlerinin gerçek pipeline davranışı (FR-QUERY-04, FR-UX-06, AC-23): 404 sayfası, sayfalama
/// çubuğu, aktif menü ve sipariş etiketleri.
/// </summary>
public sealed partial class MvcSharedViewTests : MvcIntegrationTestBase
{
    [Theory]
    [InlineData("Categories", "KATEGORİ BULUNAMADI", "Aradığınız kategori mevcut değil", "Kategori listesine dön")]
    [InlineData("Products", "ÜRÜN BULUNAMADI", "Aradığınız ürün mevcut değil", "Ürün listesine dön")]
    [InlineData("Customers", "MÜŞTERİ BULUNAMADI", "Aradığınız müşteri mevcut değil", "Müşteri listesine dön")]
    [InlineData("Suppliers", "TEDARİKÇİ BULUNAMADI", "Aradığınız tedarikçi mevcut değil", "Tedarikçi listesine dön")]
    [InlineData("Orders", "SİPARİŞ BULUNAMADI", "Aradığınız sipariş mevcut değil", "Sipariş listesine dön")]
    [InlineData(
        "StockMovements",
        "STOK HAREKETİ BULUNAMADI",
        "Aradığınız stok hareketi mevcut değil",
        "Stok hareketi listesine dön")]
    public async Task MissingRecord_ShowsSharedNotFoundPageLinkingToItsOwnList(
        string controller,
        string eyebrow,
        string heading,
        string linkText)
    {
        using var client = await CreateAdminClientAsync();

        var html = await GetHtmlAsync(client, $"/{controller}/Details/999999", HttpStatusCode.NotFound);

        Assert.Contains(eyebrow, html, StringComparison.Ordinal);
        Assert.Contains($"<h1>{heading}</h1>", html, StringComparison.Ordinal);
        Assert.Matches($"<a [^>]*href=\"/{controller}\"[^>]*>{linkText}</a>", html);
    }

    [Theory]
    [InlineData("Categories", "Kategori sayfaları", "SearchTerm=Ortak&SortOrder=NameDescending")]
    [InlineData("Customers", "Müşteri sayfaları", "SearchTerm=Ortak&SortOrder=NameDescending")]
    [InlineData("Suppliers", "Tedarikçi sayfaları", "SearchTerm=Ortak&SortOrder=CompanyNameDescending")]
    [InlineData("Products", "Ürün sayfaları", "SearchTerm=Ortak&LowStockOnly=True&SortOrder=NameDescending")]
    [InlineData("Orders", "Sipariş sayfaları", "SearchTerm=SO-2026&Type=Sale&Status=Draft&SortOrder=DateAscending")]
    [InlineData(
        "StockMovements",
        "Stok hareketi sayfaları",
        "Type=OpeningBalance&StartDate=2026-08-01&EndDate=2026-08-31&SortOrder=DateAscending")]
    public async Task ListPagination_PreservesFiltersSortAndPageSizeInBothDirections(
        string controller,
        string label,
        string filters)
    {
        using var client = await CreateAdminClientAsync();
        await SeedElevenOfEachAsync();
        var listUrl = $"/{controller}?{filters}&PageSize=10";

        var firstPage = ReadPagination(await GetHtmlAsync(client, $"{listUrl}&Page=1"), label);
        Assert.Contains("aria-disabled=\"true\">Önceki</span>", firstPage, StringComparison.Ordinal);
        Assert.Contains("Sayfa <strong>1</strong> / 2", firstPage, StringComparison.Ordinal);
        AssertPageLink(firstPage, "Sonraki", controller, $"{filters}&PageSize=10&Page=2");

        var secondPage = ReadPagination(await GetHtmlAsync(client, $"{listUrl}&Page=2"), label);
        Assert.Contains("aria-disabled=\"true\">Sonraki</span>", secondPage, StringComparison.Ordinal);
        AssertPageLink(secondPage, "Önceki", controller, $"{filters}&PageSize=10&Page=1");

        var singlePage = await GetHtmlAsync(client, $"/{controller}?{filters}&PageSize=20");
        Assert.DoesNotContain("pagination-bar", singlePage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/Categories", "/Categories")]
    [InlineData("/products/create", "/Products")]
    [InlineData("/Customers/Details/999999", "/Customers")]
    [InlineData("/Suppliers/Create", "/Suppliers")]
    [InlineData("/Orders", "/Orders")]
    [InlineData("/StockMovements", "/StockMovements")]
    [InlineData("/Home/Error", null)]
    public async Task Navigation_MarksOnlyTheCurrentSectionAsActive(string path, string? expectedHref)
    {
        using var client = await CreateAdminClientAsync();
        using var response = await client.GetAsync(path);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        var links = NavigationLinkRegex().Matches(html).Select(match => match.Value).ToList();
        Assert.Equal(7, links.Count);
        Assert.DoesNotContain(links, link => link.Contains("active-nav", StringComparison.Ordinal));
        var current = links
            .Where(link => link.Contains("aria-current=\"page\"", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(
            current,
            links.Where(link => link.Contains("app-nav-link active\"", StringComparison.Ordinal)));

        if (expectedHref is null)
        {
            Assert.Empty(current);
        }
        else
        {
            Assert.Contains($"href=\"{expectedHref}\"", Assert.Single(current), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task OrderScreens_ShowTurkishTypeAndStatusLabels()
    {
        using var client = await CreateAdminClientAsync();
        var orderId = await SeedElevenOfEachAsync();

        foreach (var path in new[] { "/", "/Orders?PageSize=10", $"/Orders/Details/{orderId}" })
        {
            var html = await GetHtmlAsync(client, path);

            Assert.Matches("order-type order-type--sale\">\\s*Satış\\s*</span>", html);
            Assert.Matches("status-badge status-badge--draft\">\\s*Taslak\\s*</span>", html);
        }

        var summary = await GetHtmlAsync(client, $"/Orders/Confirm/{orderId}");
        Assert.Contains("<dt>Müşteri</dt>", summary, StringComparison.Ordinal);
        Assert.Contains("<dd>Satış</dd>", summary, StringComparison.Ordinal);
    }

    [GeneratedRegex("<a [^>]*class=\"nav-link app-nav-link[^>]*>")]
    private static partial Regex NavigationLinkRegex();

    private async Task<HttpClient> CreateAdminClientAsync()
    {
        var client = CreateClient();
        using var response = await MvcTestClient.LoginAsync(client, StockFlowWebApplicationFactory.AdminEmail);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private static async Task<string> GetHtmlAsync(
        HttpClient client,
        string path,
        HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(expected, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private static string ReadPagination(string html, string label)
    {
        var match = Regex.Match(
            html,
            $"<nav class=\"pagination-bar\" aria-label=\"{label}\">.*?</nav>",
            RegexOptions.Singleline);
        Assert.True(match.Success, $"'{label}' sayfalama çubuğu bulunamadı.");
        return match.Value;
    }

    private static void AssertPageLink(string pagination, string text, string controller, string expectedQuery)
    {
        var match = Regex.Match(pagination, $"<a href=\"(?<href>[^\"]+)\"[^>]*>{text}</a>");
        Assert.True(match.Success, $"'{text}' bağlantısı bulunamadı.");
        var parts = match.Groups["href"].Value.Split('?', 2);

        Assert.Equal($"/{controller}", parts[0]);
        Assert.Equal(ReadQuery(expectedQuery), ReadQuery(parts[1]));
    }

    private static SortedDictionary<string, string> ReadQuery(string query)
    {
        return new SortedDictionary<string, string>(
            QueryHelpers.ParseQuery(query).ToDictionary(pair => pair.Key, pair => pair.Value.ToString()),
            StringComparer.Ordinal);
    }

    /// <summary>Her listede 10'luk sayfayı taşıran 11 kayıt yazar ve bir satış taslağının kimliğini döner.</summary>
    private async Task<int> SeedElevenOfEachAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var indexes = Enumerable.Range(1, 11).ToList();

        var categories = indexes.Select(index => NewCategory($"Ortak kategori {index:D2}")).ToList();
        var customers = indexes.Select(index => NewCustomer($"Ortak müşteri {index:D2}")).ToList();
        var suppliers = indexes.Select(index => NewSupplier($"Ortak tedarikçi {index:D2}")).ToList();
        var products = indexes
            .Select(index => NewProduct(
                categories[0],
                name: $"Ortak ürün {index:D2}",
                sku: $"ORTAK-{index:D2}",
                stockQuantity: 1,
                minimumStockQuantity: 1))
            .ToList();
        var orders = indexes
            .Select(index => NewDraft(
                OrderParty.Sale(customers[0]),
                new DateTime(2026, 9, index, 8, 0, 0, DateTimeKind.Utc),
                $"SO-2026-{index:D5}",
                createdByUserId: null,
                (products[0], 1)))
            .ToList();

        dbContext.AddRange(categories);
        dbContext.AddRange(customers);
        dbContext.AddRange(suppliers);
        dbContext.AddRange(products);
        dbContext.AddRange(orders);
        await dbContext.SaveChangesAsync();

        return orders[0].Id;
    }
}
