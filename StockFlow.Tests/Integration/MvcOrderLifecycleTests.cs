using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Entities;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Integration;

/// <summary>
/// Sipariş yaşam döngüsünü gerçek pipeline'da formdan veritabanına kadar kanıtlar: sunucu fiyatlı taslak (AC-05), onayda
/// stok ve defter (AC-01, AC-02), iptal/silme ve terminal siparişte her ekran ve gönderimin reddi (AC-04).
/// </summary>
public sealed class MvcOrderLifecycleTests : MvcIntegrationTestBase
{
    private const string ForgedAmount = "0,01";
    private const string NotDraftMessage = "Bu işlem yalnızca taslak siparişlerde yapılabilir.";

    [Theory]
    [InlineData(OrderType.Sale, StockMovementType.SaleOut, 6, 8)]
    [InlineData(OrderType.Purchase, StockMovementType.PurchaseIn, 14, 12)]
    public async Task DraftToConfirmation_UsesServerPricesAndUpdatesStockWithLedger(
        OrderType type,
        StockMovementType movementType,
        int expectedFirstStock,
        int expectedSecondStock)
    {
        var seed = await SeedAsync();
        using var employee = await CreateEmployeeClientAsync();
        using var admin = await CreateAdminClientAsync();

        var createPage = await MvcTestClient.GetPageAsync(employee, $"/Orders/Create?type={type}");
        var created = await MvcTestClient.SubmitAsync(
            employee,
            "/Orders/Create",
            createPage,
            [.. DraftFields(seed, type, (seed.FirstProductId, 3)), .. ForgedPrices()]);

        var detailsPath = created.AssertRedirect("/Orders/Details/");
        var orderId = int.Parse(detailsPath.Split('/')[^1], CultureInfo.InvariantCulture);
        Assert.Contains(
            "Taslak sipariş başarıyla oluşturuldu.",
            (await MvcTestClient.ReadAsync(employee, detailsPath)).Html,
            StringComparison.Ordinal);
        var employeeId = await QueryAsync(dbContext => dbContext.Users
            .Where(user => user.Email == StockFlowWebApplicationFactory.EmployeeEmail)
            .Select(user => user.Id)
            .SingleAsync());
        var draft = await OrderAsync(orderId);
        Assert.Equal((type, OrderStatus.Draft, 37.50m, employeeId), (draft.Type, draft.Status, draft.TotalAmount, draft.CreatedByUserId));
        Assert.Equal([(seed.FirstProductId, 3, 12.50m)], Lines(draft));
        await AssertStockAsync(seed, 10, 10, expectedMovementCount: 2);

        // Taslaktan sonra fiyat değişir: mevcut kalem snapshot'ını korur, yeni kalem güncel fiyatı alır.
        await QueryAsync(async dbContext =>
        {
            SetPrice(await dbContext.Products.SingleAsync(product => product.Id == seed.FirstProductId), 20m);
            return await dbContext.SaveChangesAsync();
        });
        var editPath = $"/Orders/Edit/{orderId}";
        var edited = await MvcTestClient.SubmitAsync(
            employee,
            editPath,
            await MvcTestClient.GetPageAsync(employee, editPath),
            [.. DraftFields(seed, type, (seed.FirstProductId, 4), (seed.SecondProductId, 2)), .. ForgedPrices()]);

        edited.AssertRedirect(detailsPath);
        var updated = await OrderAsync(orderId);
        Assert.Equal(66m, updated.TotalAmount);
        Assert.Equal([(seed.FirstProductId, 4, 12.50m), (seed.SecondProductId, 2, 8m)], Lines(updated));
        await AssertStockAsync(seed, 10, 10, expectedMovementCount: 2);

        var confirmPath = $"/Orders/Confirm/{orderId}";
        var confirmed = await MvcTestClient.SubmitAsync(
            admin,
            confirmPath,
            await MvcTestClient.GetPageAsync(admin, confirmPath));

        confirmed.AssertRedirect(detailsPath);
        var details = (await MvcTestClient.ReadAsync(admin, detailsPath)).Html;
        Assert.Contains("Sipariş başarıyla onaylandı.", details, StringComparison.Ordinal);
        Assert.Contains("status-badge--confirmed", details, StringComparison.Ordinal);
        Assert.DoesNotContain($"/Orders/Edit/{orderId}", details, StringComparison.Ordinal);
        Assert.Equal(OrderStatus.Confirmed, (await OrderAsync(orderId)).Status);
        await AssertStockAsync(seed, expectedFirstStock, expectedSecondStock, expectedMovementCount: 4);
        var movements = await QueryAsync(dbContext => dbContext.StockMovements
            .Where(movement => movement.OrderId == orderId)
            .OrderBy(movement => movement.ProductId)
            .Select(movement => new { movement.Id, movement.ProductId, movement.Type, movement.Quantity })
            .ToListAsync());
        Assert.Equal(
            [(seed.FirstProductId, movementType, 4), (seed.SecondProductId, movementType, 2)],
            movements.Select(movement => (movement.ProductId, movement.Type, movement.Quantity)));
        var movementPage = await MvcTestClient.ReadAsync(employee, $"/StockMovements/Details/{movements[0].Id}");
        Assert.Equal(HttpStatusCode.OK, movementPage.Status);
        Assert.Contains("LIFE-1", movementPage.Html, StringComparison.Ordinal);
        Assert.Contains(draft.OrderNumber, movementPage.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Cancel", "Sipariş başarıyla iptal edildi.", OrderStatus.Cancelled)]
    [InlineData("Delete", "Taslak sipariş başarıyla silindi.", null)]
    public async Task DraftCancellationAndDeletion_CompleteWithoutTouchingStock(
        string action,
        string message,
        OrderStatus? expectedStatus)
    {
        var seed = await SeedAsync();
        using var admin = await CreateAdminClientAsync();
        var path = $"/Orders/{action}/{seed.DraftOrderId}";

        var response = await MvcTestClient.SubmitAsync(admin, path, await MvcTestClient.GetPageAsync(admin, path));

        var target = response.AssertRedirect("/Orders");
        Assert.Equal(expectedStatus is null ? "/Orders" : $"/Orders/Details/{seed.DraftOrderId}", target);
        Assert.Contains(message, (await MvcTestClient.ReadAsync(admin, target)).Html, StringComparison.Ordinal);
        Assert.Equal(expectedStatus, await QueryAsync(dbContext => dbContext.Orders
            .Where(order => order.Id == seed.DraftOrderId)
            .Select(order => (OrderStatus?)order.Status)
            .SingleOrDefaultAsync()));
        await AssertStockAsync(seed, 10, 10, expectedMovementCount: 2);
    }

    [Theory]
    [InlineData(OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task TerminalOrder_RejectsEveryScreenAndSubmissionWith409(OrderStatus status)
    {
        var seed = await SeedAsync(status);
        using var admin = await CreateAdminClientAsync();
        var before = await SnapshotAsync(seed.DraftOrderId);
        var version = ("RowVersion", await QueryAsync(dbContext => RowVersions.OfOrderAsync(dbContext, seed.DraftOrderId)));

        foreach (var (action, message) in new[]
                 {
                     ("Edit", "Yalnızca taslak siparişler düzenlenebilir."),
                     ("Confirm", NotDraftMessage),
                     ("Cancel", NotDraftMessage),
                     ("Delete", NotDraftMessage)
                 })
        {
            AssertDetailsConflict(await MvcTestClient.ReadAsync(admin, $"/Orders/{action}/{seed.DraftOrderId}"), message);
        }

        foreach (var (action, message, fields) in new (string, string, (string, string)[])[]
                 {
                     ("Edit", NotDraftMessage, DraftFields(seed, OrderType.Sale, (seed.FirstProductId, 9))),
                     ("Confirm", NotDraftMessage, [version]),
                     ("Cancel", NotDraftMessage, [version]),
                     ("Delete", "Yalnızca taslak siparişler silinebilir.", [version])
                 })
        {
            AssertDetailsConflict(
                await MvcTestClient.PostWithTokenAsync(admin, $"/Orders/{action}/{seed.DraftOrderId}", fields),
                message);
        }

        Assert.Equal(before, await SnapshotAsync(seed.DraftOrderId));
    }

    [Theory]
    [InlineData("Edit")]
    [InlineData("Confirm")]
    [InlineData("Cancel")]
    [InlineData("Delete")]
    public async Task Submission_WhenOrderDoesNotExist_ReturnsSharedNotFoundPage(string action)
    {
        var seed = await SeedAsync();
        using var admin = await CreateAdminClientAsync();

        var response = await MvcTestClient.PostWithTokenAsync(
            admin,
            $"/Orders/{action}/999999",
            DraftFields(seed, OrderType.Sale, (seed.FirstProductId, 1)));

        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Contains("Aradığınız sipariş mevcut değil", response.Html, StringComparison.Ordinal);
    }

    private static void AssertDetailsConflict(MvcResponse response, string message)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.Status);
        Assert.Contains("SİPARİŞ DETAYI", response.Html, StringComparison.Ordinal);
        Assert.Contains(message, response.Html, StringComparison.Ordinal);
    }

    private static (string Key, string Value)[] DraftFields(
        SeededOrders seed,
        OrderType type,
        params (int ProductId, int Quantity)[] lines)
    {
        return
        [
            ("Input.Type", type.ToString()),
            type == OrderType.Sale
                ? ("Input.CustomerId", Text(seed.CustomerId))
                : ("Input.SupplierId", Text(seed.SupplierId)),
            .. lines.SelectMany((line, index) => new[]
            {
                ($"Input.Items[{index}].ProductId", Text(line.ProductId)),
                ($"Input.Items[{index}].Quantity", Text(line.Quantity))
            })
        ];
    }

    // İstemcinin gönderdiği fiyat ve toplam bağlanmamalıdır (AC-05).
    private static (string Key, string Value)[] ForgedPrices()
    {
        return
        [
            ("Input.Items[0].UnitPrice", ForgedAmount),
            ("Input.TotalAmount", ForgedAmount),
            ("Input.Status", nameof(OrderStatus.Confirmed))
        ];
    }

    private static string Text(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static IEnumerable<(int, int, decimal)> Lines(Order order)
    {
        return order.Items.OrderBy(item => item.ProductId).Select(item => (item.ProductId, item.Quantity, item.UnitPrice));
    }

    private Task<Order> OrderAsync(int orderId)
    {
        return QueryAsync(dbContext => dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .SingleAsync(order => order.Id == orderId));
    }

    private async Task AssertStockAsync(SeededOrders seed, int first, int second, int expectedMovementCount)
    {
        await QueryAsync(async dbContext =>
        {
            Assert.Equal(
                [first, second],
                await dbContext.Products.OrderBy(product => product.Id).Select(product => product.StockQuantity).ToListAsync());
            Assert.Equal(expectedMovementCount, await dbContext.StockMovements.CountAsync());
            await StockLedgerAssertions.AssertLedgerMatchesStockAsync(dbContext);
            return true;
        });
    }

    private async Task<string> SnapshotAsync(int orderId)
    {
        var order = await OrderAsync(orderId);
        var stocks = await QueryAsync(dbContext => dbContext.Products
            .OrderBy(product => product.Id)
            .Select(product => product.StockQuantity)
            .ToListAsync());
        var movementCount = await QueryAsync(dbContext => dbContext.StockMovements.CountAsync());

        return string.Join(
            '|',
            order.Status,
            order.TotalAmount,
            Convert.ToBase64String(order.RowVersion),
            string.Join(',', Lines(order)),
            string.Join(',', stocks),
            movementCount);
    }

    /// <summary>Stoklu iki ürün, bir müşteri, bir tedarikçi ve istenen duruma taşınmış tek satış siparişi yazar.</summary>
    private Task<SeededOrders> SeedAsync(OrderStatus status = OrderStatus.Draft)
    {
        return QueryAsync(async dbContext =>
        {
            var category = NewCategory("Yaşam döngüsü kategorisi");
            var first = NewProduct(category, name: "Birinci döngü ürünü", sku: "LIFE-1", price: 12.50m, stockQuantity: 10);
            var second = NewProduct(category, name: "İkinci döngü ürünü", sku: "LIFE-2", price: 8m, stockQuantity: 10);

            // Kimlik sırası beklenen kalem ve stok sırasıyla eşleşsin diye ürünler tek tek kaydedilir.
            dbContext.Add(first);
            await dbContext.SaveChangesAsync();
            dbContext.Add(second);
            await dbContext.SaveChangesAsync();

            var customer = NewCustomer("Döngü müşterisi");
            var supplier = NewSupplier("Döngü tedarikçisi");
            var order = NewSaleDraft(customer, (first, 1)).WithStatus(status);
            dbContext.AddRange(customer, supplier, order);
            await dbContext.SaveChangesAsync();

            return new SeededOrders(first.Id, second.Id, customer.Id, supplier.Id, order.Id);
        });
    }

    private sealed record SeededOrders(
        int FirstProductId,
        int SecondProductId,
        int CustomerId,
        int SupplierId,
        int DraftOrderId);
}
