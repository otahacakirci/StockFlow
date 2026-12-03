using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using StockFlow.Web.ModelBinding;
using StockFlow.Web.ViewModels.Products;

namespace StockFlow.Tests.ModelBinding;

public sealed class TurkishDecimalModelBinderTests
{
    private const string ModelName = "Input.Value";

    private static readonly IModelMetadataProvider MetadataProvider = new ServiceCollection()
        .AddLogging()
        .AddMvcCore()
        .AddDataAnnotations()
        .Services
        .BuildServiceProvider()
        .GetRequiredService<IModelMetadataProvider>();

    /// <summary>Binder'ın alana bağımsız olduğunu kanıtlayan, fiyat dışı decimal alanlar.</summary>
    private sealed class DecimalFields
    {
        [Display(Name = "Alış maliyeti")]
        public decimal UnitCost { get; set; }

        public decimal Discount { get; set; }
    }

    public static TheoryData<Type, string, string> Fields => new()
    {
        { typeof(ProductCreateInputModel), nameof(ProductCreateInputModel.Price), "Fiyat" },
        { typeof(ProductUpdateInputModel), nameof(ProductUpdateInputModel.Price), "Fiyat" },
        { typeof(DecimalFields), nameof(DecimalFields.UnitCost), "Alış maliyeti" },
        { typeof(DecimalFields), nameof(DecimalFields.Discount), nameof(DecimalFields.Discount) }
    };

    [Theory]
    [InlineData("19,34", "19.34")]
    [InlineData("19,3", "19.3")]
    [InlineData("19", "19")]
    [InlineData(" 19,34 ", "19.34")]
    [InlineData("-2,5", "-2.5")]
    public async Task BindModelAsync_AcceptsPlainTurkishDecimalValues(
        string rawValue,
        string expectedInvariantValue)
    {
        var bindingContext = CreateBindingContext(
            rawValue,
            typeof(DecimalFields),
            nameof(DecimalFields.UnitCost));

        await new TurkishDecimalModelBinder().BindModelAsync(bindingContext);

        Assert.True(bindingContext.Result.IsModelSet);
        Assert.Equal(
            decimal.Parse(expectedInvariantValue, CultureInfo.InvariantCulture),
            Assert.IsType<decimal>(bindingContext.Result.Model));
        var modelState = bindingContext.ModelState[ModelName]!;
        Assert.Empty(modelState.Errors);
        Assert.Equal(rawValue, modelState.AttemptedValue);
    }

    [Theory]
    [InlineData("19.34")]
    [InlineData("1.234,56")]
    [InlineData("19,345")]
    [InlineData("12 345,67")]
    [InlineData("999999999999999999999999999999999999,99")]
    public async Task BindModelAsync_RejectsAmbiguousOrUnsupportedValues(string rawValue)
    {
        var bindingContext = CreateBindingContext(
            rawValue,
            typeof(DecimalFields),
            nameof(DecimalFields.UnitCost));

        await new TurkishDecimalModelBinder().BindModelAsync(bindingContext);

        Assert.False(bindingContext.Result.IsModelSet);
        Assert.Equal(
            "Alış maliyeti alanını 19,34 biçiminde, virgülden sonra en fazla iki basamakla girin.",
            Assert.Single(bindingContext.ModelState[ModelName]!.Errors).ErrorMessage);
        Assert.Equal(rawValue, bindingContext.ModelState[ModelName]!.AttemptedValue);
    }

    [Theory]
    [MemberData(nameof(Fields))]
    public async Task BindModelAsync_NamesTheFieldFromMetadataWhenFormatIsInvalid(
        Type container,
        string property,
        string expectedName)
    {
        var bindingContext = CreateBindingContext("19.34", container, property);

        await new TurkishDecimalModelBinder().BindModelAsync(bindingContext);

        Assert.Equal(
            $"{expectedName} alanını 19,34 biçiminde, virgülden sonra en fazla iki basamakla girin.",
            Assert.Single(bindingContext.ModelState[ModelName]!.Errors).ErrorMessage);
    }

    [Theory]
    [MemberData(nameof(Fields))]
    public async Task BindModelAsync_RejectsEmptyValueWithFieldName(
        Type container,
        string property,
        string expectedName)
    {
        var bindingContext = CreateBindingContext(string.Empty, container, property);

        await new TurkishDecimalModelBinder().BindModelAsync(bindingContext);

        Assert.False(bindingContext.Result.IsModelSet);
        Assert.Equal(
            $"{expectedName} alanı zorunludur.",
            Assert.Single(bindingContext.ModelState[ModelName]!.Errors).ErrorMessage);
    }

    private static ModelBindingContext CreateBindingContext(string rawValue, Type container, string property)
    {
        var actionContext = new ActionContext(
            new DefaultHttpContext(),
            new RouteData(),
            new ActionDescriptor());
        var metadata = MetadataProvider.GetMetadataForProperty(container, property);
        var query = new QueryCollection(new Dictionary<string, StringValues>
        {
            [ModelName] = rawValue
        });
        var valueProvider = new QueryStringValueProvider(
            BindingSource.Query,
            query,
            CultureInfo.InvariantCulture);

        return DefaultModelBindingContext.CreateBindingContext(
            actionContext,
            valueProvider,
            metadata,
            bindingInfo: null,
            ModelName);
    }
}
