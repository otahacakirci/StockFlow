using System.Reflection;
using StockFlow.ViewModels.Orders;

namespace StockFlow.Tests.ViewModels;

/// <summary>
/// Hiçbir ekran modeli offset'siz <see cref="DateTime"/> taşımaz; anlar <see cref="DateTimeOffset"/>,
/// takvim günü filtreleri <see cref="DateOnly"/> ile ifade edilir (DEC-017).
/// </summary>
public sealed class ViewModelTimestampTypeTests
{
    [Fact]
    public void ViewModels_DoNotExposeOffsetlessDateTime()
    {
        var offsetless = typeof(OrderListItemViewModel).Assembly
            .GetTypes()
            .Where(type => type.Namespace?.StartsWith("StockFlow.ViewModels", StringComparison.Ordinal) == true)
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(property =>
                (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType) == typeof(DateTime))
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")
            .ToList();

        Assert.Empty(offsetless);
    }
}
