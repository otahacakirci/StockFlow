using System.Reflection;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Tests.ViewModels;

/// <summary>
/// Hiçbir ekran modeli offset'siz <see cref="DateTime"/> taşımaz; anlar <see cref="DateTimeOffset"/>,
/// takvim günü filtreleri <see cref="DateOnly"/> ile ifade edilir (DEC-017).
/// </summary>
public sealed class ViewModelTimestampTypeTests
{
    private const string ViewModelNamespace = "StockFlow.Web.ViewModels";

    [Fact]
    public void ViewModels_DoNotExposeOffsetlessDateTime()
    {
        // Namespace taşınırsa filtre boş kalıp testi sessizce geçirmesin.
        Assert.StartsWith(ViewModelNamespace, typeof(OrderListItemViewModel).Namespace);
        var viewModelTypes = typeof(OrderListItemViewModel).Assembly
            .GetTypes()
            .Where(type => type.Namespace?.StartsWith(ViewModelNamespace, StringComparison.Ordinal) == true)
            .ToList();
        Assert.NotEmpty(viewModelTypes);

        var offsetless = viewModelTypes
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(property =>
                (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType) == typeof(DateTime))
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")
            .ToList();

        Assert.Empty(offsetless);
    }
}
