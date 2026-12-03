using System.Reflection;
using StockFlow.Application.Orders;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Tests.ViewModels;

/// <summary>
/// Hiçbir ekran modeli veya Application çıktı DTO'su offset'siz <see cref="DateTime"/> taşımaz; anlar
/// <see cref="DateTimeOffset"/>, takvim günü filtreleri <see cref="DateOnly"/> ile ifade edilir (DEC-017).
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

        Assert.Empty(OffsetlessProperties(viewModelTypes));
    }

    [Fact]
    public void ApplicationContracts_DoNotExposeOffsetlessDateTime()
    {
        var contractTypes = typeof(OrderDetailResponse).Assembly
            .GetTypes()
            .Where(type => type.Name.EndsWith("Response", StringComparison.Ordinal)
                || type.Name.EndsWith("Request", StringComparison.Ordinal))
            .ToList();
        Assert.Contains(typeof(OrderDetailResponse), contractTypes);

        Assert.Empty(OffsetlessProperties(contractTypes));
    }

    private static IReadOnlyList<string> OffsetlessProperties(IEnumerable<Type> types)
    {
        return types
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(property =>
                (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType) == typeof(DateTime))
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")
            .ToList();
    }
}
