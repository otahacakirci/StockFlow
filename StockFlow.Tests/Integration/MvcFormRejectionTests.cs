using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Bütün kayıt formlarında retlerin (<c>ModelState</c> ve Service) gerçek pipeline'da HTTP 400 döndüğünü, girilen
/// değerlerle seçim listelerinin korunduğunu ve hiçbir şey yazılmadığını kanıtlar (FR-PARTY-05, FR-UX-01, NFR-ERR-06).
/// </summary>
public sealed class MvcFormRejectionTests : MvcIntegrationTestBase
{
    private const string InvalidEmail = "gecersiz-eposta";

    [Fact]
    public async Task CategoryForms_WhenModelStateIsInvalid_Return400WithInput()
    {
        var seed = await SeedAsync();
        using var client = await CreateAdminClientAsync();
        var tooLongName = new string('k', Category.MaximumNameLength + 1);

        var create = await PostAsync(client, "/Categories/Create", ("Name", tooLongName));
        var edit = await PostAsync(client, $"/Categories/Edit/{seed.CategoryId}", ("Input.Name", tooLongName));

        AssertRejected(create, "Name", "Kategori adı en fazla");
        AssertInputValue(create.Html, "Name", tooLongName);
        AssertRejected(edit, "Input.Name", "Kategori adı en fazla");
        AssertInputValue(edit.Html, "Input.Name", tooLongName);
        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task CustomerForms_WhenModelStateIsInvalid_Return400WithInput()
    {
        var seed = await SeedAsync();
        using var client = await CreateAdminClientAsync();

        var create = await PostAsync(client, "/Customers/Create", ("Name", "Korunan müşteri"), ("Email", InvalidEmail));
        var edit = await PostAsync(
            client,
            $"/Customers/Edit/{seed.CustomerId}",
            ("Input.Name", "Korunan müşteri"),
            ("Input.Email", InvalidEmail));

        AssertRejected(create, "Email", "Geçerli bir e-posta adresi girilmelidir.");
        AssertInputValue(create.Html, "Name", "Korunan müşteri");
        AssertInputValue(create.Html, "Email", InvalidEmail);
        AssertRejected(edit, "Input.Email", "Geçerli bir e-posta adresi girilmelidir.");
        AssertInputValue(edit.Html, "Input.Name", "Korunan müşteri");
        AssertInputValue(edit.Html, "Input.Email", InvalidEmail);
        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task SupplierForms_WhenModelStateIsInvalid_Return400WithInput()
    {
        var seed = await SeedAsync();
        using var client = await CreateAdminClientAsync();

        var create = await PostAsync(
            client,
            "/Suppliers/Create",
            ("CompanyName", "Korunan tedarikçi"),
            ("Email", InvalidEmail));
        var edit = await PostAsync(
            client,
            $"/Suppliers/Edit/{seed.SupplierId}",
            ("Input.CompanyName", "Korunan tedarikçi"),
            ("Input.Email", InvalidEmail));

        AssertRejected(create, "Email", "Geçerli bir e-posta adresi girilmelidir.");
        AssertInputValue(create.Html, "CompanyName", "Korunan tedarikçi");
        AssertInputValue(create.Html, "Email", InvalidEmail);
        AssertRejected(edit, "Input.Email", "Geçerli bir e-posta adresi girilmelidir.");
        AssertInputValue(edit.Html, "Input.CompanyName", "Korunan tedarikçi");
        AssertInputValue(edit.Html, "Input.Email", InvalidEmail);
        await AssertNothingWrittenAsync();
    }

    [Theory]
    [InlineData("19.34", "FRM-NEW", "Input.Price", "Fiyat alanını 19,34 biçiminde")]
    [InlineData("19,34", "FRM-1", "Input.Sku", "SKU")]
    public async Task ProductForms_WhenRejectedByModelStateOrService_Return400WithInputAndCategories(
        string price,
        string sku,
        string field,
        string message)
    {
        // İlk vaka binder'ın ModelState reddi, ikincisi Service'in yinelenen SKU reddidir.
        var seed = await SeedAsync();
        using var client = await CreateAdminClientAsync();
        var categoryId = Text(seed.CategoryId);
        (string Key, string Value)[] fields =
        [
            ("Input.Name", "Korunan ürün"),
            ("Input.Sku", sku),
            ("Input.Price", price),
            ("Input.MinimumStockQuantity", "3"),
            ("Input.CategoryId", categoryId)
        ];

        var create = await PostAsync(client, "/Products/Create", [.. fields, ("Input.StockQuantity", "7")]);
        // Düzenlenen ikinci üründür; FRM-1 birinci ürüne aittir. Form güncel satır sürümüyle gönderilir (DEC-019).
        var editPath = $"/Products/Edit/{seed.SecondProductId}";
        var edit = await PostAsync(client, editPath, [.. fields, await RowVersionFieldAsync(client, editPath)]);

        foreach (var response in new[] { create, edit })
        {
            AssertRejected(response, field, message);
            AssertInputValue(response.Html, "Input.Name", "Korunan ürün");
            AssertInputValue(response.Html, "Input.Sku", sku);
            AssertInputValue(response.Html, "Input.Price", price);
            AssertSelectedOption(response.Html, categoryId, "Form kategorisi");
        }

        AssertInputValue(create.Html, "Input.StockQuantity", "7");
        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task OrderForms_WhenModelStateIsInvalid_Return400WithInputAndSelections()
    {
        var seed = await SeedAsync();
        using var client = await CreateAdminClientAsync();
        (string Key, string Value)[] fields =
        [
            ("Input.Type", Text((int)OrderType.Sale)),
            ("Input.CustomerId", Text(seed.CustomerId)),
            ("Input.Items[0].ProductId", Text(seed.SecondProductId)),
            ("Input.Items[0].Quantity", "0")
        ];

        var create = await PostAsync(client, "/Orders/Create", fields);
        var editPath = $"/Orders/Edit/{seed.DraftOrderId}";
        var edit = await PostAsync(client, editPath, [.. fields, await RowVersionFieldAsync(client, editPath)]);

        foreach (var response in new[] { create, edit })
        {
            AssertRejected(response, "Input.Items[0].Quantity", "Miktar sıfırdan büyük olmalıdır.");
            AssertInputValue(response.Html, "Input.Items[0].Quantity", "0");
            AssertSelectedOption(response.Html, Text(seed.CustomerId), "Form müşterisi");
            AssertSelectedOption(response.Html, Text(seed.SecondProductId), "İkinci form ürünü");
            Assert.Contains("Birinci form ürünü", response.Html, StringComparison.Ordinal);
            Assert.Contains("Form tedarikçisi", response.Html, StringComparison.Ordinal);
        }

        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task OrderForms_WhenPartyAndProductAreMissing_Return400WithInputAndSelections()
    {
        var seed = await SeedAsync();
        using var client = await CreateAdminClientAsync();
        var missingId = Text(int.MaxValue);
        (string Key, string Value)[] fields =
        [
            ("Input.Type", Text((int)OrderType.Purchase)),
            ("Input.SupplierId", missingId),
            ("Input.Items[0].ProductId", missingId),
            ("Input.Items[0].Quantity", "7")
        ];

        var create = await PostAsync(client, "/Orders/Create", fields);
        var editPath = $"/Orders/Edit/{seed.DraftOrderId}";
        var edit = await PostAsync(client, editPath, [.. fields, await RowVersionFieldAsync(client, editPath)]);

        foreach (var response in new[] { create, edit })
        {
            AssertRejected(response, "Input.SupplierId", "Sipariş için seçilen tedarikçi bulunamadı.");
            AssertRejected(response, "Input.Items[0].ProductId", "1. sipariş kalemine ait ürün bulunamadı.");
            AssertInputValue(response.Html, "Input.Items[0].Quantity", "7");
            Assert.Contains("Form tedarikçisi", response.Html, StringComparison.Ordinal);
            Assert.Contains("Birinci form ürünü", response.Html, StringComparison.Ordinal);
        }

        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task InvalidEditForm_WhenRecordCannotBeEdited_KeepsTheReloadStatus()
    {
        var seed = await SeedAsync();
        using var client = await CreateAdminClientAsync();

        var missingProduct = await PostAsync(client, $"/Products/Edit/{int.MaxValue}", ("Input.Name", string.Empty));
        var terminalOrder = await PostAsync(
            client,
            $"/Orders/Edit/{seed.CancelledOrderId}",
            ("Input.Type", Text((int)OrderType.Sale)));

        Assert.Equal(HttpStatusCode.NotFound, missingProduct.Status);
        Assert.Equal(HttpStatusCode.Conflict, terminalOrder.Status);
        await AssertNothingWrittenAsync();
    }

    private static string Text(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static void AssertRejected((HttpStatusCode Status, string Html) response, string field, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Matches(
            $"data-valmsg-for=\"{Regex.Escape(field)}\"[^>]*>(<span[^>]*>)?[^<]*{Regex.Escape(message)}",
            response.Html);
    }

    private static void AssertInputValue(string html, string name, string value)
    {
        Assert.Matches(
            $"<input(?=[^>]*\\sname=\"{Regex.Escape(name)}\")(?=[^>]*\\svalue=\"{Regex.Escape(value)}\")[^>]*>",
            html);
    }

    private static void AssertSelectedOption(string html, string value, string text)
    {
        Assert.Matches(
            $"<option(?=[^>]*\\svalue=\"{Regex.Escape(value)}\")(?=[^>]*\\sselected)[^>]*>{Regex.Escape(text)}",
            html);
    }

    private static async Task<(string Key, string Value)> RowVersionFieldAsync(HttpClient client, string editPath)
    {
        var page = await MvcTestClient.GetPageAsync(client, editPath);
        return ("Input.RowVersion", MvcTestClient.ExtractInputValue(page, "Input.RowVersion"));
    }

    private async Task<HttpClient> CreateAdminClientAsync()
    {
        var client = CreateClient();
        using var login = await MvcTestClient.LoginAsync(client, StockFlowWebApplicationFactory.AdminEmail);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private static async Task<(HttpStatusCode Status, string Html)> PostAsync(
        HttpClient client,
        string path,
        params (string Key, string Value)[] fields)
    {
        // Antiforgery belirteci oturuma bağlıdır; reddedilecek hedef 404 veya 409 olabileceği için sabit formdan alınır.
        var token = await MvcTestClient.GetAntiforgeryTokenAsync(client, "/Categories/Create");
        using var response = await client.PostAsync(
            path,
            MvcTestClient.CreateForm([.. fields, ("__RequestVerificationToken", token)]));

        return (response.StatusCode, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }

    private async Task<SeededForms> SeedAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var category = NewCategory("Form kategorisi");
        var first = NewProduct(category, name: "Birinci form ürünü", sku: "FRM-1", price: 5m);
        var second = NewProduct(category, name: "İkinci form ürünü", sku: "FRM-2", price: 5m);
        var customer = NewCustomer("Form müşterisi");
        var supplier = NewSupplier("Form tedarikçisi");
        var draft = NewSaleDraft(customer, (first, 1));
        var cancelled = NewSaleDraft(customer, (first, 1)).Cancelled();
        dbContext.AddRange(category, first, second, customer, supplier, draft, cancelled);
        await dbContext.SaveChangesAsync();

        return new SeededForms(category.Id, second.Id, customer.Id, supplier.Id, draft.Id, cancelled.Id);
    }

    // Reddedilen hiçbir istek kayıt eklememeli veya mevcut kaydı değiştirmemelidir.
    private async Task AssertNothingWrittenAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal("Form kategorisi", (await dbContext.Categories.SingleAsync()).Name);
        Assert.Equal("Form müşterisi", (await dbContext.Customers.SingleAsync()).Name);
        Assert.Equal("Form tedarikçisi", (await dbContext.Suppliers.SingleAsync()).CompanyName);
        Assert.Equal(
            ["FRM-1", "FRM-2"],
            await dbContext.Products.OrderBy(product => product.Id).Select(product => product.Sku).ToListAsync());
        Assert.Equal(2, await dbContext.Orders.CountAsync());
        Assert.Equal([1, 1], await dbContext.OrderItems.Select(item => item.Quantity).ToListAsync());
    }

    private sealed record SeededForms(
        int CategoryId,
        int SecondProductId,
        int CustomerId,
        int SupplierId,
        int DraftOrderId,
        int CancelledOrderId);
}
