using System.Net;
using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Entities;
using StockFlow.Tests.Controllers;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Erişim matrisindeki bütün uçları gerçek pipeline'da dener (DESIGN §4, AC-06): anonim yönlendirme, Employee'nin Admin
/// uçlarından reddi, antiforgery zorunluluğu ve Admin eylemlerinin Employee'ye gösterilmemesi.
/// </summary>
public sealed class MvcAuthorizationTests : MvcIntegrationTestBase
{
    [Fact]
    public async Task Anonymous_IsSentToLoginByEveryProtectedEndpoint()
    {
        var records = await SeedAsync();
        using var client = CreateClient();

        foreach (var endpoint in ControllerAccessMatrix.Endpoints
                     .Where(endpoint => endpoint.Access != EndpointAccess.Anonymous))
        {
            using var response = await SendAsync(client, endpoint, records, content: null);

            AssertRedirectsTo("/Account/Login", endpoint, response);
        }

        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task Employee_IsDeniedByEveryAdminEndpointWithoutChangingData()
    {
        var records = await SeedAsync();
        using var employee = await CreateEmployeeClientAsync();
        var token = await MvcTestClient.GetAntiforgeryTokenAsync(employee, "/Customers/Create");
        var endpoints = ControllerAccessMatrix.Endpoints
            .Where(endpoint => endpoint.Access == EndpointAccess.Admin)
            .ToList();

        Assert.NotEmpty(endpoints);
        foreach (var endpoint in endpoints)
        {
            using var response = await SendAsync(
                employee,
                endpoint,
                records,
                MvcTestClient.CreateForm(("Name", "Yetkisiz kayıt"), ("__RequestVerificationToken", token)));

            AssertRedirectsTo("/Account/AccessDenied", endpoint, response);
        }

        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task EveryPostEndpoint_RejectsRequestWithoutAntiforgeryToken()
    {
        var records = await SeedAsync();
        using var admin = await CreateAdminClientAsync();

        foreach (var endpoint in ControllerAccessMatrix.Endpoints
                     .Where(endpoint => endpoint.Verb == ControllerAccessMatrix.Post))
        {
            using var response = await SendAsync(
                admin,
                endpoint,
                records,
                MvcTestClient.CreateForm(("Name", "Korumasız kayıt")));

            Assert.True(
                response.StatusCode == HttpStatusCode.BadRequest,
                $"{endpoint} antiforgery olmadan {response.StatusCode} döndü.");
        }

        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task Employee_IsNotOfferedAdminActionsThatAdminSees()
    {
        var records = await SeedAsync();
        using var admin = await CreateAdminClientAsync();
        using var employee = await CreateEmployeeClientAsync();
        (string Page, string[] AdminLinks, string[] SharedLinks)[] screens =
        [
            ($"/Orders/Details/{records["Orders"]}", ["/Orders/Confirm/", "/Orders/Cancel/", "/Orders/Delete/"], ["/Orders/Edit/"]),
            ("/Categories", ["/Categories/Create", "/Categories/Edit/", "/Categories/Delete/"], ["/Categories/Details/"]),
            ($"/Categories/Details/{records["Categories"]}", ["/Categories/Edit/", "/Categories/Delete/"], []),
            ("/Products", ["/Products/Create", "/Products/Edit/", "/Products/Delete/"], ["/Products/Details/"]),
            ($"/Products/Details/{records["Products"]}", ["/Products/Edit/", "/Products/Delete/"], []),
            ("/Customers", ["/Customers/Delete/"], ["/Customers/Create", "/Customers/Edit/"]),
            ($"/Customers/Details/{records["Customers"]}", ["/Customers/Delete/"], ["/Customers/Edit/"])
        ];

        foreach (var (page, adminLinks, sharedLinks) in screens)
        {
            var adminHtml = (await MvcTestClient.ReadAsync(admin, page)).Html;
            var employeeHtml = (await MvcTestClient.ReadAsync(employee, page)).Html;

            Assert.All(adminLinks.Concat(sharedLinks), link => Assert.Contains($"href=\"{link}", adminHtml, StringComparison.Ordinal));
            Assert.All(sharedLinks, link => Assert.Contains($"href=\"{link}", employeeHtml, StringComparison.Ordinal));
            Assert.All(adminLinks, link => Assert.DoesNotContain($"href=\"{link}", employeeHtml, StringComparison.Ordinal));
        }
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        ControllerEndpoint endpoint,
        IReadOnlyDictionary<string, int> records,
        HttpContent? content)
    {
        var takesId = endpoint.FindMethod().GetParameters().Any(parameter => parameter.Name == "id");
        var path = $"/{endpoint.ControllerName}/{endpoint.Action}"
            + (takesId ? $"/{records[endpoint.ControllerName]}" : string.Empty);

        return endpoint.Verb == ControllerAccessMatrix.Post
            ? await client.PostAsync(path, content ?? MvcTestClient.CreateForm())
            : await client.GetAsync(path);
    }

    private static void AssertRedirectsTo(string target, ControllerEndpoint endpoint, HttpResponseMessage response)
    {
        var location = response.Headers.Location?.OriginalString;
        Assert.True(
            response.StatusCode == HttpStatusCode.Redirect && location!.Contains(target, StringComparison.Ordinal),
            $"{endpoint}: {response.StatusCode} {location}; beklenen yönlendirme {target}.");
    }

    /// <summary>Silinebilir birer kayıt ve ayrı bir ürüne bağlı taslak sipariş; hiçbir reddedilen istek bunları değiştiremez.</summary>
    private async Task<IReadOnlyDictionary<string, int>> SeedAsync()
    {
        var category = NewCategory("Yetki kategorisi");
        var emptyCategory = NewCategory("Boş yetki kategorisi");
        var orderedProduct = NewProduct(category, name: "Siparişli yetki ürünü", sku: "AUTH-1");
        var product = NewProduct(category, name: "Serbest yetki ürünü", sku: "AUTH-2");
        var customer = NewCustomer("Serbest yetki müşterisi");
        var orderCustomer = NewCustomer("Siparişli yetki müşterisi");
        var supplier = NewSupplier("Yetki tedarikçisi");
        var order = NewSaleDraft(orderCustomer, (orderedProduct, 1));
        await SaveAsync(category, emptyCategory, orderedProduct, product, customer, orderCustomer, supplier, order);

        return new Dictionary<string, int>
        {
            ["Categories"] = emptyCategory.Id,
            ["Products"] = product.Id,
            ["Customers"] = customer.Id,
            ["Suppliers"] = supplier.Id,
            ["Orders"] = order.Id,
            ["StockMovements"] = 1
        };
    }

    private Task<bool> AssertUnchangedAsync()
    {
        return QueryAsync(async dbContext =>
        {
            Assert.Equal(
                ["Boş yetki kategorisi", "Yetki kategorisi"],
                (await dbContext.Categories.Select(category => category.Name).ToListAsync()).Order(StringComparer.Ordinal));
            Assert.Equal(2, await dbContext.Products.CountAsync());
            Assert.Equal(2, await dbContext.Customers.CountAsync());
            Assert.Equal("Yetki tedarikçisi", (await dbContext.Suppliers.SingleAsync()).CompanyName);
            Assert.Equal(OrderStatus.Draft, (await dbContext.Orders.SingleAsync()).Status);
            Assert.Equal(0, await dbContext.StockMovements.CountAsync());
            return true;
        });
    }
}
