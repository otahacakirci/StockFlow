using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Entities;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Kayıt ekranlarının kritik kullanıcı akışlarını gerçek pipeline'da kanıtlar: oluştur → detay → dolu düzenleme formu →
/// kaydet → sil, geçmişli kaydın silinememesi, yok kayda gönderim, dönüş URL'si ve ürün stoğunun formdan değişmemesi.
/// </summary>
public sealed class MvcRecordLifecycleTests : MvcIntegrationTestBase
{
    private const string LocalReturnQuery = "?SearchTerm=ofis&Page=3&PageSize=50";

    [Fact]
    public Task Category_CanBeCreatedEditedAndDeleted()
    {
        return AssertLifecycleAsync(
            "Categories",
            "Kategori",
            createPrefix: string.Empty,
            new FormField("Name", "Yeni döngü kategorisi", "Güncel döngü kategorisi"));
    }

    [Fact]
    public Task Customer_CanBeCreatedAndEditedByEmployeeAndDeletedByAdmin()
    {
        return AssertLifecycleAsync(
            "Customers",
            "Müşteri",
            createPrefix: string.Empty,
            new FormField("Name", "Yeni döngü müşterisi", "Güncel döngü müşterisi"),
            new FormField("Email", "yeni@example.com", "guncel@example.com"),
            new FormField("Phone", "555 100 10 10", "555 200 20 20"),
            new FormField("Address", "Yeni döngü adresi", "Güncel döngü adresi"));
    }

    [Fact]
    public Task Supplier_CanBeCreatedEditedAndDeleted()
    {
        return AssertLifecycleAsync(
            "Suppliers",
            "Tedarikçi",
            createPrefix: string.Empty,
            new FormField("CompanyName", "Yeni döngü tedarikçisi", "Güncel döngü tedarikçisi"),
            new FormField("Email", "yeni@example.com", "guncel@example.com"),
            new FormField("Phone", "555 100 10 10", "555 200 20 20"),
            new FormField("Address", "Yeni döngü adresi", "Güncel döngü adresi"));
    }

    [Fact]
    public async Task Product_CanBeCreatedEditedAndDeleted()
    {
        var first = NewCategory("İlk ürün kategorisi");
        var second = NewCategory("İkinci ürün kategorisi");
        await SaveAsync(first, second);

        await AssertLifecycleAsync(
            "Products",
            "Ürün",
            createPrefix: "Input.",
            new FormField("Name", "Yeni döngü ürünü", "Güncel döngü ürünü"),
            new FormField("Sku", "CYCLE-1", "CYCLE-2"),
            new FormField("Price", "19,34", "21,05"),
            new FormField("MinimumStockQuantity", "3", "4"),
            new FormField("CategoryId", Text(first.Id), Text(second.Id), first.Name, second.Name));
    }

    [Fact]
    public async Task ProductEdit_IgnoresPostedStockAndShowsServerStockOnRejection()
    {
        var category = NewCategory("Stok koruma kategorisi");
        var product = NewProduct(category, name: "Stoklu ürün", sku: "STOCK-1", stockQuantity: 7);
        await SaveAsync(product);
        using var admin = await CreateAdminClientAsync();
        var path = $"/Products/Edit/{product.Id}";
        (string, string)[] fields =
        [
            ("Input.Name", "Stoklu ürün güncel"),
            ("Input.Sku", "STOCK-1"),
            ("Input.MinimumStockQuantity", "1"),
            ("Input.CategoryId", Text(category.Id)),
            ("Input.StockQuantity", "999")
        ];

        var rejected = await MvcTestClient.SubmitAsync(
            admin,
            path,
            await MvcTestClient.GetPageAsync(admin, path),
            [.. fields, ("Input.Price", "19.34")]);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.Status);
        Assert.Contains("aria-label=\"Mevcut stok miktarı\">7<", rejected.Html, StringComparison.Ordinal);

        var saved = await MvcTestClient.SubmitAsync(admin, path, rejected.Html, [.. fields, ("Input.Price", "19,34")]);

        saved.AssertRedirect($"/Products/Details/{product.Id}");
        await QueryAsync(async dbContext =>
        {
            var current = await dbContext.Products.AsNoTracking().SingleAsync();
            Assert.Equal(("Stoklu ürün güncel", 7), (current.Name, current.StockQuantity));
            Assert.Equal(1, await dbContext.StockMovements.CountAsync());
            await StockLedgerAssertions.AssertLedgerMatchesStockAsync(dbContext);
            return true;
        });
    }

    [Theory]
    [InlineData("Categories", "Bağlı ürünü bulunan kategori")]
    [InlineData("Products", "geçmişi bulunan ürün fiziksel olarak silinemez")]
    [InlineData("Customers", "Sipariş geçmişi bulunan müşteri")]
    [InlineData("Suppliers", "Sipariş geçmişi bulunan tedarikçi")]
    public async Task Delete_WhenRecordHasHistory_Returns409AndKeepsRecord(string controller, string message)
    {
        var records = await SeedReferencedRecordsAsync();
        using var admin = await CreateAdminClientAsync();
        var path = $"/{controller}/Delete/{records[controller]}";

        var response = await MvcTestClient.SubmitAsync(admin, path, await MvcTestClient.GetPageAsync(admin, path));

        Assert.Equal(HttpStatusCode.Conflict, response.Status);
        Assert.Contains(message, response.Html, StringComparison.Ordinal);
        Assert.Equal(
            HttpStatusCode.OK,
            (await MvcTestClient.ReadAsync(admin, $"/{controller}/Details/{records[controller]}")).Status);
    }

    [Theory]
    [InlineData("Categories", "Aradığınız kategori mevcut değil")]
    [InlineData("Products", "Aradığınız ürün mevcut değil")]
    [InlineData("Customers", "Aradığınız müşteri mevcut değil")]
    [InlineData("Suppliers", "Aradığınız tedarikçi mevcut değil")]
    public async Task Submission_WhenRecordDoesNotExist_ReturnsSharedNotFoundPage(string controller, string heading)
    {
        var category = NewCategory("Yok kayıt kategorisi");
        await SaveAsync(category);
        using var admin = await CreateAdminClientAsync();
        (string, string)[] validEditFields =
        [
            ("Input.Name", "Olmayan kayıt"),
            ("Input.CompanyName", "Olmayan kayıt"),
            ("Input.Sku", "MISSING-1"),
            ("Input.Price", "10,00"),
            ("Input.MinimumStockQuantity", "0"),
            ("Input.CategoryId", Text(category.Id))
        ];

        foreach (var action in new[] { "Edit", "Delete" })
        {
            var response = await MvcTestClient.PostWithTokenAsync(admin, $"/{controller}/{action}/999999", validEditFields);

            Assert.Equal(HttpStatusCode.NotFound, response.Status);
            Assert.Contains(heading, response.Html, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("Categories")]
    [InlineData("Products")]
    [InlineData("Customers")]
    [InlineData("Suppliers")]
    [InlineData("Orders")]
    public async Task EditPages_KeepLocalReturnUrlAndReplaceExternalOne(string controller)
    {
        var records = await SeedReferencedRecordsAsync();
        using var admin = await CreateAdminClientAsync();
        var path = $"/{controller}/Edit/{records[controller]}";
        var local = $"/{controller}{LocalReturnQuery}";
        // Sipariş formu dış adreste liste yerine siparişin detayına döner.
        var fallback = controller == "Orders" ? $"/Orders/Details/{records[controller]}" : $"/{controller}";

        foreach (var (requested, expected) in new[]
                 {
                     (local, local),
                     ($"https://example.com/{controller}", fallback),
                     ($"//example.com/{controller}", fallback),
                     (string.Empty, fallback)
                 })
        {
            var opened = await MvcTestClient.GetPageAsync(admin, $"{path}?returnUrl={Uri.EscapeDataString(requested)}");
            AssertReturnUrl(WebUtility.HtmlDecode(opened), expected);

            // Reddedilen gönderim de aynı güvenli hedefi taşır.
            var rejected = await MvcTestClient.PostWithTokenAsync(admin, path, ("returnUrl", requested));
            Assert.Equal(HttpStatusCode.BadRequest, rejected.Status);
            AssertReturnUrl(rejected.Html, expected);
        }
    }

    private async Task AssertLifecycleAsync(
        string controller,
        string noun,
        string createPrefix,
        params FormField[] fields)
    {
        using var admin = await CreateAdminClientAsync();
        using var employee = await CreateEmployeeClientAsync();
        // Müşteri kaydını Employee de oluşturup düzenleyebilir; silme Admin'indir (AC-06).
        var editor = controller == "Customers" ? employee : admin;

        var created = await MvcTestClient.SubmitAsync(
            editor,
            $"/{controller}/Create",
            await MvcTestClient.GetPageAsync(editor, $"/{controller}/Create"),
            [.. fields.Select(field => (createPrefix + field.Name, field.Created))]);

        var detailsPath = created.AssertRedirect($"/{controller}/Details/");
        var id = detailsPath.Split('/')[^1];
        var createdDetails = (await MvcTestClient.ReadAsync(editor, detailsPath)).Html;
        Assert.Contains($"{noun} başarıyla oluşturuldu.", createdDetails, StringComparison.Ordinal);
        Assert.All(fields, field => Assert.Contains(field.ShownCreated, createdDetails, StringComparison.Ordinal));

        var editPath = $"/{controller}/Edit/{id}";
        var editPage = await MvcTestClient.GetPageAsync(editor, editPath);
        Assert.All(fields, field => AssertFormValue(WebUtility.HtmlDecode(editPage), "Input." + field.Name, field.Created));

        var updated = await MvcTestClient.SubmitAsync(
            editor,
            editPath,
            editPage,
            [.. fields.Select(field => ("Input." + field.Name, field.Updated))]);

        updated.AssertRedirect(detailsPath);
        var updatedDetails = (await MvcTestClient.ReadAsync(editor, detailsPath)).Html;
        Assert.Contains($"{noun} başarıyla güncellendi.", updatedDetails, StringComparison.Ordinal);
        Assert.All(fields, field => Assert.Contains(field.ShownUpdated, updatedDetails, StringComparison.Ordinal));

        var deletePath = $"/{controller}/Delete/{id}";
        var deletePage = await MvcTestClient.GetPageAsync(admin, deletePath);
        Assert.Contains(fields[0].Updated, WebUtility.HtmlDecode(deletePage), StringComparison.Ordinal);
        var deleted = await MvcTestClient.SubmitAsync(admin, deletePath, deletePage);

        Assert.Equal($"/{controller}", deleted.AssertRedirect($"/{controller}"));
        Assert.Contains(
            $"{noun} başarıyla silindi.",
            (await MvcTestClient.ReadAsync(admin, $"/{controller}")).Html,
            StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await MvcTestClient.ReadAsync(admin, detailsPath)).Status);
    }

    /// <summary>Alanın formda dolu geldiğini input, textarea veya seçili option üzerinden doğrular.</summary>
    private static void AssertFormValue(string html, string name, string value)
    {
        var field = Regex.Escape(name);
        var text = Regex.Escape(value);
        Assert.Matches(
            $"<input(?=[^>]*\\sname=\"{field}\")(?=[^>]*\\svalue=\"{text}\")[^>]*>"
            + $"|<textarea[^>]*\\sname=\"{field}\"[^>]*>\\s*{text}</textarea>"
            + $"|<select[^>]*\\sname=\"{field}\"[^>]*>(?:(?!</select>).)*?<option(?=[^>]*\\svalue=\"{text}\")(?=[^>]*\\sselected)",
            Regex.Replace(html, "\\r?\\n", " "));
    }

    private static void AssertReturnUrl(string html, string expected)
    {
        Assert.Equal(expected, MvcTestClient.ExtractInputValue(html, "returnUrl"));
        Assert.Matches($"<a href=\"{Regex.Escape(expected)}\"[^>]*>İptal</a>", html);
    }

    private static string Text(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Her kayıt türünden geçmişi olan birer kayıt yazar ve liste adına göre kimliklerini döner.</summary>
    private async Task<IReadOnlyDictionary<string, int>> SeedReferencedRecordsAsync()
    {
        var category = NewCategory("Geçmişli kategori");
        var product = NewProduct(category, name: "Geçmişli ürün", sku: "HISTORY-1", stockQuantity: 2);
        var customer = NewCustomer("Geçmişli müşteri");
        var supplier = NewSupplier("Geçmişli tedarikçi");
        var sale = NewSaleDraft(customer, (product, 1));
        var purchase = NewPurchaseDraft(supplier, (product, 1));
        await SaveAsync(category, product, customer, supplier, sale, purchase);

        return new Dictionary<string, int>
        {
            ["Categories"] = category.Id,
            ["Products"] = product.Id,
            ["Customers"] = customer.Id,
            ["Suppliers"] = supplier.Id,
            ["Orders"] = sale.Id
        };
    }

    private sealed record FormField(
        string Name,
        string Created,
        string Updated,
        string? CreatedLabel = null,
        string? UpdatedLabel = null)
    {
        public string ShownCreated => CreatedLabel ?? Created;

        public string ShownUpdated => UpdatedLabel ?? Updated;
    }
}
