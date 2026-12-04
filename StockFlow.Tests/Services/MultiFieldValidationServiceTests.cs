using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.Application.Categories;
using StockFlow.Application.Common;
using StockFlow.Application.Customers;
using StockFlow.Application.Orders;
using StockFlow.Application.Products;
using StockFlow.Application.Suppliers;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Identity;
using StockFlow.Tests.Infrastructure;

namespace StockFlow.Tests.Services;

/// <summary>
/// Form doğrulayan Service'lerin bütün alan hatalarını tek sonuçta döndürdüğünü ve hiçbir şey yazmadığını kanıtlar (AC-16).
/// </summary>
public sealed class MultiFieldValidationServiceTests : SqlServerDatabaseTestBase
{
    private const string UserId = "multi-validation-user";

    [Fact]
    public async Task CustomerCreate_ReportsEveryInvalidField()
    {
        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateCustomerService(dbContext, NullLogger<CustomerService>.Instance);

        var result = await service.CreateAsync(new CustomerRequest
        {
            Name = "   ",
            Email = "gecersiz",
            Phone = "telefon-degil",
            Address = new string('a', 501)
        });

        AssertErrors(
            result.Errors,
            (CustomerServiceErrorCodes.NameRequired, "Name"),
            (CustomerServiceErrorCodes.EmailInvalid, "Email"),
            (CustomerServiceErrorCodes.PhoneInvalid, "Phone"),
            (CustomerServiceErrorCodes.AddressTooLong, "Address"));
        Assert.False(await dbContext.Customers.AnyAsync());
    }

    [Fact]
    public async Task SupplierCreate_ReportsEveryInvalidField()
    {
        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateSupplierService(dbContext, NullLogger<SupplierService>.Instance);

        var result = await service.CreateAsync(new SupplierRequest
        {
            CompanyName = new string('s', 201),
            Email = "gecersiz",
            Phone = new string('1', 33)
        });

        AssertErrors(
            result.Errors,
            (SupplierServiceErrorCodes.CompanyNameTooLong, "CompanyName"),
            (SupplierServiceErrorCodes.EmailInvalid, "Email"),
            (SupplierServiceErrorCodes.PhoneTooLong, "Phone"));
        Assert.False(await dbContext.Suppliers.AnyAsync());
    }

    [Fact]
    public async Task CategoryCreate_NamesTheInvalidField()
    {
        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateCategoryService(dbContext, NullLogger<CategoryService>.Instance);

        var result = await service.CreateAsync(new CategoryRequest { Name = " " });

        AssertErrors(result.Errors, (CategoryServiceErrorCodes.NameRequired, "Name"));
    }

    [Fact]
    public async Task ProductCreate_ReportsFieldErrorsTogetherWithDuplicateSku()
    {
        var seed = await SeedAsync();
        await using var dbContext = CreateDbContext();
        var service = TestServices.CreateProductService(dbContext, TimeProvider.System, NullLogger<ProductService>.Instance);

        var result = await service.CreateAsync(new CreateProductRequest
        {
            Name = "",
            Sku = seed.Sku,
            Price = 0m,
            StockQuantity = -1,
            MinimumStockQuantity = -1,
            CategoryId = 0
        });

        AssertErrors(
            result.Errors,
            (ProductServiceErrorCodes.NameRequired, "Name"),
            (ProductServiceErrorCodes.PriceInvalid, "Price"),
            (ProductServiceErrorCodes.MinimumStockQuantityInvalid, "MinimumStockQuantity"),
            (ProductServiceErrorCodes.CategoryInvalid, "CategoryId"),
            (ProductServiceErrorCodes.StockQuantityInvalid, "StockQuantity"),
            (ProductServiceErrorCodes.SkuDuplicate, "Sku"));
        Assert.Equal(1, await dbContext.Products.CountAsync());
    }

    [Fact]
    public async Task ProductUpdate_ReportsEveryInvalidFieldAndKeepsProduct()
    {
        var seed = await SeedAsync();
        await using (var dbContext = CreateDbContext())
        {
            var service = TestServices.CreateProductService(dbContext, TimeProvider.System, NullLogger<ProductService>.Instance);

            var result = await service.UpdateAsync(seed.ProductId, new UpdateProductRequest
            {
                Name = "",
                Sku = "",
                Price = -1m,
                CategoryId = seed.CategoryId,
                RowVersion = await RowVersions.OfProductAsync(dbContext, seed.ProductId)
            });

            AssertErrors(
                result.Errors,
                (ProductServiceErrorCodes.NameRequired, "Name"),
                (ProductServiceErrorCodes.SkuRequired, "Sku"),
                (ProductServiceErrorCodes.PriceInvalid, "Price"));
        }

        await using var verification = CreateDbContext();
        Assert.Equal(seed.Sku, (await verification.Products.SingleAsync()).Sku);
    }

    [Fact]
    public async Task DraftCreate_ReportsPartyAndEveryInvalidItem()
    {
        var seed = await SeedAsync();
        await using var dbContext = CreateDbContext();

        var result = await CreateOrderService(dbContext).CreateDraftAsync(
            new OrderDraftRequest
            {
                Type = OrderType.Sale,
                CustomerId = null,
                Items =
                [
                    new OrderItemRequest { ProductId = 0, Quantity = 1 },
                    new OrderItemRequest { ProductId = seed.ProductId, Quantity = 0 },
                    new OrderItemRequest { ProductId = seed.ProductId, Quantity = 1 }
                ]
            },
            UserId);

        AssertErrors(
            result.Errors,
            (OrderServiceErrorCodes.InvalidParty, "CustomerId"),
            (OrderServiceErrorCodes.InvalidProduct, "Items[0].ProductId"),
            (OrderServiceErrorCodes.InvalidQuantity, "Items[1].Quantity"),
            (OrderServiceErrorCodes.DuplicateProduct, "Items"));
        Assert.False(await dbContext.Orders.AnyAsync());
    }

    [Fact]
    public async Task DraftCreate_ReportsMissingPartyAndEveryMissingProduct()
    {
        var seed = await SeedAsync();
        await using var dbContext = CreateDbContext();

        var result = await CreateOrderService(dbContext).CreateDraftAsync(
            new OrderDraftRequest
            {
                Type = OrderType.Sale,
                CustomerId = int.MaxValue,
                Items =
                [
                    new OrderItemRequest { ProductId = seed.ProductId, Quantity = 1 },
                    new OrderItemRequest { ProductId = int.MaxValue, Quantity = 1 },
                    new OrderItemRequest { ProductId = int.MaxValue - 1, Quantity = 1 }
                ]
            },
            UserId);

        Assert.All(result.Errors, error => Assert.Equal(ServiceErrorCategory.NotFound, error.Category));
        Assert.Equal(
            [
                (CustomerServiceErrorCodes.CustomerNotFound, "CustomerId"),
                (ProductServiceErrorCodes.ProductNotFound, "Items[1].ProductId"),
                (ProductServiceErrorCodes.ProductNotFound, "Items[2].ProductId")
            ],
            result.Errors.Select(error => (error.Code, error.Field!)));
        Assert.False(await dbContext.Orders.AnyAsync());
    }

    private static void AssertErrors(
        IReadOnlyList<ServiceError> errors,
        params (string Code, string Field)[] expected)
    {
        Assert.All(errors, error => Assert.Equal(ServiceErrorCategory.Validation, error.Category));
        Assert.Equal(expected, errors.Select(error => (error.Code, error.Field!)));
    }

    private static OrderService CreateOrderService(StockFlow.Infrastructure.Data.ApplicationDbContext dbContext)
    {
        return TestServices.CreateOrderService(
            dbContext,
            NullLogger<OrderService>.Instance,
            TimeProvider.System);
    }

    private async Task<(int CategoryId, int ProductId, string Sku)> SeedAsync()
    {
        await using var dbContext = CreateDbContext();
        var product = TestEntities.NewProduct(
            Category.Create("Kategori"),
            name: "Mevcut ürün",
            sku: "MULTI-SKU",
            price: 5m);
        dbContext.Products.Add(product);
        dbContext.Users.Add(new ApplicationUser
        {
            Id = UserId,
            UserName = UserId,
            SecurityStamp = Guid.NewGuid().ToString("N")
        });
        await dbContext.SaveChangesAsync();
        return (product.CategoryId, product.Id, product.Sku);
    }
}
