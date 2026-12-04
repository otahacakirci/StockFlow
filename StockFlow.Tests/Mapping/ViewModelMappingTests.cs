using System.Reflection;
using StockFlow.Application.Categories;
using StockFlow.Application.Customers;
using StockFlow.Application.Orders;
using StockFlow.Application.Products;
using StockFlow.Application.StockMovements;
using StockFlow.Application.Suppliers;
using StockFlow.Domain.Entities;
using StockFlow.Web.Mapping;
using StockFlow.Web.ViewModels.Categories;
using StockFlow.Web.ViewModels.Customers;
using StockFlow.Web.ViewModels.Orders;
using StockFlow.Web.ViewModels.Products;
using StockFlow.Web.ViewModels.StockMovements;
using StockFlow.Web.ViewModels.Suppliers;

namespace StockFlow.Tests.Mapping;

/// <summary>
/// Elle yazılan ViewModel ↔ DTO eşlemelerinin hiçbir alanı atlamadığını kanıtlar (DB'siz). Her eşleyici, bütün
/// alanları varsayılan olmayan değerlerle doldurulmuş bir kaynakla çalıştırılır; yeni bir alan eşlenmezse test kırılır.
/// </summary>
public sealed class ViewModelMappingTests
{
    private static readonly string[] CompleteMapperNames = ["ToRequest", "ToViewModel", "ToViewModels"];

    public static TheoryData<string, Type> CompleteMappers()
    {
        var data = new TheoryData<string, Type>();
        foreach (var method in DiscoverCompleteMappers())
        {
            data.Add(method.DeclaringType!.Name + "." + method.Name, method.GetParameters()[0].ParameterType);
        }

        return data;
    }

    [Fact]
    public void MapperDiscovery_FindsEveryDomainMapping()
    {
        var declaringTypes = DiscoverCompleteMappers().Select(method => method.DeclaringType).Distinct().ToList();

        Assert.Equal(7, declaringTypes.Count);
        Assert.Contains(typeof(OrderMappings), declaringTypes);
        Assert.True(DiscoverCompleteMappers().Count >= 30);
    }

    [Theory]
    [MemberData(nameof(CompleteMappers))]
    public void Mapper_CarriesEveryField(string mapperName, Type sourceType)
    {
        var method = Assert.Single(
            DiscoverCompleteMappers(),
            candidate => candidate.DeclaringType!.Name + "." + candidate.Name == mapperName
                && candidate.GetParameters()[0].ParameterType == sourceType);
        var source = Sample(sourceType, "value");

        var mapped = method.Invoke(null, [source]);

        Assert.NotNull(mapped);
        Assert.Equivalent(source, mapped, strict: true);
    }

    // ServiceError.Field istek özelliği adlarını taşır; controller bunları aynı adlı form alanına yazar.
    [Theory]
    [InlineData(typeof(CategoryInputModel), typeof(CategoryRequest))]
    [InlineData(typeof(CustomerInputModel), typeof(CustomerRequest))]
    [InlineData(typeof(SupplierInputModel), typeof(SupplierRequest))]
    [InlineData(typeof(ProductCreateInputModel), typeof(CreateProductRequest))]
    [InlineData(typeof(ProductUpdateInputModel), typeof(UpdateProductRequest))]
    [InlineData(typeof(OrderDraftInputModel), typeof(OrderDraftRequest))]
    [InlineData(typeof(OrderItemInputModel), typeof(OrderItemRequest))]
    [InlineData(typeof(OrderDraftActionInputModel), typeof(OrderDraftActionRequest))]
    [InlineData(typeof(CategoryListQueryModel), typeof(CategoryListRequest))]
    [InlineData(typeof(CustomerListQueryModel), typeof(CustomerListRequest))]
    [InlineData(typeof(SupplierListQueryModel), typeof(SupplierListRequest))]
    [InlineData(typeof(ProductListQueryModel), typeof(ProductListRequest))]
    [InlineData(typeof(OrderListQueryModel), typeof(OrderListRequest))]
    [InlineData(typeof(StockMovementListQueryModel), typeof(StockMovementListRequest))]
    public void InputModelAndRequest_ExposeTheSameFieldsWithTheSameDefaults(Type inputModel, Type request)
    {
        Assert.Equal(PropertyNames(inputModel), PropertyNames(request));
        Assert.Equivalent(Activator.CreateInstance(inputModel), Activator.CreateInstance(request), strict: true);
    }

    [Fact]
    public void ProductResponse_FillsEditFormWithVersionAndWithoutStock()
    {
        var response = new ProductResponse(4, "Kalem", "PEN-1", 19.34m, 8, 2, 3, "Kırtasiye", false, true, "AAAAAAAAB9E=");

        var input = response.ToInputModel();

        Assert.Equivalent(
            new ProductUpdateInputModel
            {
                Name = "Kalem",
                Sku = "PEN-1",
                Price = 19.34m,
                MinimumStockQuantity = 2,
                CategoryId = 3,
                RowVersion = "AAAAAAAAB9E="
            },
            input,
            strict: true);
    }

    [Fact]
    public void OrderDraftEditResponse_FillsFormWithPartyItemsInOrderAndVersion()
    {
        var response = new OrderDraftEditResponse(
            9,
            "SO-2026-00009",
            new DateTimeOffset(2026, 9, 1, 9, 0, 0, TimeSpan.Zero),
            OrderType.Sale,
            5,
            null,
            50m,
            [
                new OrderDraftEditItemResponse(11, "Kalem", "PEN-1", 2, 10m),
                new OrderDraftEditItemResponse(12, "Defter", "NOTE-1", 3, 10m)
            ],
            "AAAAAAAAB9E=");

        var input = response.ToInputModel();

        Assert.Equal(OrderType.Sale, input.Type);
        Assert.Equal(5, input.CustomerId);
        Assert.Null(input.SupplierId);
        Assert.Equal([(11, 2), (12, 3)], input.Items.Select(item => (item.ProductId, item.Quantity)));
        Assert.Equal("AAAAAAAAB9E=", input.RowVersion);
    }

    private static IReadOnlyList<MethodInfo> DiscoverCompleteMappers()
    {
        return typeof(OrderMappings).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(OrderMappings).Namespace)
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            .Where(method => CompleteMapperNames.Contains(method.Name))
            .ToList();
    }

    private static IEnumerable<string> PropertyNames(Type type)
    {
        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal);
    }

    private static object Sample(Type type, string name)
    {
        var target = Nullable.GetUnderlyingType(type) ?? type;
        if (target == typeof(string))
        {
            return "sample-" + name;
        }

        if (target == typeof(int))
        {
            return name.Length + 40;
        }

        if (target == typeof(decimal))
        {
            return 19.34m;
        }

        if (target == typeof(bool))
        {
            return true;
        }

        if (target.IsEnum)
        {
            return Enum.GetValues(target).Cast<object>().Last();
        }

        if (target == typeof(DateOnly))
        {
            return new DateOnly(2026, 9, 1);
        }

        if (target == typeof(DateTimeOffset))
        {
            return new DateTimeOffset(2026, 9, 1, 12, 30, 0, TimeSpan.Zero);
        }

        if (target.IsGenericType
            && (target.GetGenericTypeDefinition() == typeof(List<>)
                || target.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)))
        {
            var itemType = target.GetGenericArguments()[0];
            var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(itemType))!;
            list.Add(Sample(itemType, name + "Item"));
            return list;
        }

        var constructor = target.GetConstructors()
            .OrderByDescending(candidate => candidate.GetParameters().Length)
            .First();
        var instance = constructor.Invoke(constructor.GetParameters()
            .Select(parameter => Sample(parameter.ParameterType, parameter.Name!))
            .ToArray());
        if (constructor.GetParameters().Length == 0)
        {
            foreach (var property in target.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                         .Where(property => property.CanWrite))
            {
                property.SetValue(instance, Sample(property.PropertyType, property.Name));
            }
        }

        return instance;
    }
}
